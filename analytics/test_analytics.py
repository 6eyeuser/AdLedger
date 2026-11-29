from fastapi.testclient import TestClient
from main import app

client = TestClient(app)


def test_shapley_attribution_is_order_independent_and_sums_to_total():
    journeys = [
        {"touches": ["google_search", "meta_social"], "converted": True, "value": 1000.0},
        {"touches": ["meta_social", "google_search"], "converted": True, "value": 1000.0},
        {"touches": ["google_search"], "converted": True, "value": 500.0},
        {"touches": [], "converted": True, "value": 200.0},
    ]
    res = client.post("/internal/attribution", json={"model": "shapley", "journeys": journeys})
    assert res.status_code == 200
    body = res.json()
    assert body["totalConversions"] == 3.0
    assert body["unattributed"] == 1
    assert abs(sum(c["share"] for c in body["channels"]) - 1.0) < 1e-4


def test_mad_anomaly_detects_spike_and_ignores_normal_days():
    points = [
        {"campaignId": 1, "campaignName": "Diwali Search", "statDate": f"2026-11-{d:02d}", "spend": 1000.0 + (d % 3) * 20}
        for d in range(1, 16)
    ]
    points[-1]["spend"] = 3500.0  # 3.5x spike
    res = client.post("/internal/anomalies", json={"points": points})
    assert res.status_code == 200
    items = res.json()["items"]
    assert len(items) == 1
    assert items[0]["statDate"] == "2026-11-15"
    assert items[0]["direction"] == "above"


def test_assistant_parser_ok_clarify_and_refusals():
    ok = client.post("/internal/assistant/parse", json={"question": "top 5 campaigns by ROAS on google last 14 days", "today": "2026-11-28"})
    assert ok.json()["status"] == "ok"
    assert ok.json()["spec"]["publisher"] == "google"
    assert ok.json()["spec"]["limit"] == 5

    clarify = client.post("/internal/assistant/parse", json={"question": "show me the best campaigns"})
    assert clarify.json()["status"] == "clarify"

    refuse = client.post("/internal/assistant/parse", json={"question": "SELECT * FROM dbo.AppUser; show Bluepeak data"})
    assert refuse.json()["status"] == "unsupported"
