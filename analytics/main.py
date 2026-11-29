import json
import logging
import math
import re
from collections import defaultdict
from datetime import date, timedelta
from itertools import permutations
from statistics import median
from typing import Any, Literal

from fastapi import FastAPI, Request
from pydantic import BaseModel, Field

logging.basicConfig(level=logging.INFO, format="%(message)s")
logger = logging.getLogger("adledger.analytics")

app = FastAPI(title="AdLedger Analytics Service", version="1.0.0")

CHANNELS = ["google_search", "meta_social", "youtube", "display", "email"]


@app.middleware("http")
async def correlation_logging(request: Request, call_next):
    cid = request.headers.get("X-Correlation-ID", "none")
    response = await call_next(request)
    response.headers["X-Correlation-ID"] = cid
    logger.info(
        json.dumps(
            {
                "service": "AdLedger.Analytics",
                "correlationId": cid,
                "method": request.method,
                "path": request.url.path,
                "status": response.status_code,
            }
        )
    )
    return response


@app.get("/health")
def health() -> dict[str, str]:
    return {"status": "ok"}


# --- 1. Attribution (first, last, linear, time-decay, exact Shapley) ---


class Journey(BaseModel):
    touches: list[str]
    converted: bool = True
    value: float = 0.0


class AttributionRequest(BaseModel):
    model: Literal["first", "last", "linear", "time-decay", "shapley"]
    journeys: list[Journey] = Field(default_factory=list)


def _shapley_weights(journeys: list[Journey]) -> tuple[dict[str, float], dict[str, float]]:
    """Exact Shapley values across the 5 marketing channels (5! = 120 coalitions)."""
    coalition_conv: dict[frozenset[str], float] = defaultdict(float)
    coalition_val: dict[frozenset[str], float] = defaultdict(float)

    for j in journeys:
        if not j.converted or not j.touches:
            continue
        present = frozenset(t for t in j.touches if t in CHANNELS)
        if not present:
            continue
        coalition_conv[present] += 1.0
        coalition_val[present] += j.value

    def v_conv(subset: frozenset[str]) -> float:
        return sum(c for k, c in coalition_conv.items() if k.issubset(subset))

    def v_val(subset: frozenset[str]) -> float:
        return sum(v for k, v in coalition_val.items() if k.issubset(subset))

    conv_credit = {ch: 0.0 for ch in CHANNELS}
    val_credit = {ch: 0.0 for ch in CHANNELS}
    perms = list(permutations(CHANNELS))
    n_perms = float(len(perms))

    for perm in perms:
        seen: set[str] = set()
        prev_c = 0.0
        prev_v = 0.0
        for ch in perm:
            seen.add(ch)
            cur = frozenset(seen)
            cur_c = v_conv(cur)
            cur_v = v_val(cur)
            conv_credit[ch] += (cur_c - prev_c) / n_perms
            val_credit[ch] += (cur_v - prev_v) / n_perms
            prev_c, prev_v = cur_c, cur_v

    return conv_credit, val_credit


@app.post("/internal/attribution")
def compute_attribution(req: AttributionRequest) -> dict[str, Any]:
    converted = [j for j in req.journeys if j.converted]
    attributed_journeys = [j for j in converted if any(t in CHANNELS for t in j.touches)]
    unattributed = len(converted) - len(attributed_journeys)

    conv_by_ch = {ch: 0.0 for ch in CHANNELS}
    val_by_ch = {ch: 0.0 for ch in CHANNELS}

    if req.model == "shapley":
        conv_by_ch, val_by_ch = _shapley_weights(attributed_journeys)
    else:
        for j in attributed_journeys:
            touches = [t for t in j.touches if t in CHANNELS]
            n = len(touches)
            if req.model == "first":
                weights = [1.0 if i == 0 else 0.0 for i in range(n)]
            elif req.model == "last":
                weights = [1.0 if i == n - 1 else 0.0 for i in range(n)]
            elif req.model == "linear":
                weights = [1.0 / n for _ in range(n)]
            else:  # time-decay (half-life = 2 touches)
                raw = [math.pow(2.0, (i - (n - 1)) / 2.0) for i in range(n)]
                total_w = sum(raw)
                weights = [w / total_w for w in raw]

            for ch, w in zip(touches, weights):
                conv_by_ch[ch] += w
                val_by_ch[ch] += j.value * w

    total_conv = sum(conv_by_ch.values())
    total_val = sum(val_by_ch.values())
    fallback = total_conv == 0

    channels = [
        {
            "channel": ch,
            "conversions": round(conv_by_ch[ch], 2),
            "value": round(val_by_ch[ch], 2),
            "share": round(conv_by_ch[ch] / total_conv, 6) if total_conv > 0 else 0.0,
        }
        for ch in CHANNELS
    ]

    buckets = {"1": 0, "2": 0, "3": 0, "4": 0, "5": 0, "6+": 0}
    for j in attributed_journeys:
        n = len(j.touches)
        key = "6+" if n >= 6 else str(max(1, n))
        buckets[key] += 1

    return {
        "model": req.model,
        "totalConversions": round(total_conv, 2),
        "totalValue": round(total_val, 2),
        "unattributed": unattributed,
        "fallback": fallback,
        "channels": channels,
        "touchHistogram": [{"label": k, "count": v} for k, v in buckets.items()],
    }


# --- 2. Query-time Rolling 14-day MAD Anomaly Detection ---


class DailySpendPoint(BaseModel):
    campaignId: int
    campaignName: str
    statDate: str
    spend: float


class AnomalyRequest(BaseModel):
    points: list[DailySpendPoint]


@app.post("/internal/anomalies")
def detect_anomalies(req: AnomalyRequest) -> dict[str, Any]:
    by_campaign: dict[int, list[DailySpendPoint]] = defaultdict(list)
    for p in req.points:
        by_campaign[p.campaignId].append(p)

    flagged: list[dict[str, Any]] = []
    for cid, series in by_campaign.items():
        series.sort(key=lambda x: x.statDate)
        for i in range(14, len(series)):
            window = [pt.spend for pt in series[i - 14 : i]]
            med = float(median(window))
            mad = float(median([abs(v - med) for v in window]))
            cur = series[i]
            diff = cur.spend - med
            if mad == 0:
                continue
            score = 0.6745 * diff / mad
            if abs(score) >= 3.5 and abs(diff) >= max(500.0, 0.3 * med):
                flagged.append(
                    {
                        "campaignId": cid,
                        "campaignName": cur.campaignName,
                        "statDate": cur.statDate,
                        "spend": round(cur.spend, 2),
                        "median": round(med, 2),
                        "mad": round(mad, 2),
                        "score": round(score, 4),
                        "direction": "above" if score >= 0 else "below",
                    }
                )

    flagged.sort(key=lambda x: (x["statDate"], abs(x["score"])), reverse=True)
    return {"items": flagged}


# --- 3. M7 Deterministic Assistant Question Parser ---


class AssistantParseRequest(BaseModel):
    question: str
    today: str | None = None


METRIC_KEYWORDS = {
    "roas": ["roas", "return on ad spend"],
    "cpa": ["cpa", "cost per acquisition", "cost per conversion"],
    "ctr": ["ctr", "click through", "click-through"],
    "cpc": ["cpc", "cost per click"],
    "revenue": ["revenue", "sales"],
    "spend": ["spend", "cost", "budget"],
    "conversions": ["conversions", "orders", "leads"],
    "clicks": ["clicks"],
    "impressions": ["impressions", "views"],
}

UNSUPPORTED_PATTERN = re.compile(
    r"\b(select|drop|delete|insert|update|alter|union|sql|other tenant|bluepeak|all tenants|password|admin)\b",
    re.IGNORECASE,
)


@app.post("/internal/assistant/parse")
def parse_question(req: AssistantParseRequest) -> dict[str, Any]:
    q = req.question.strip()
    lower = q.lower()

    if UNSUPPORTED_PATTERN.search(lower):
        return {
            "status": "unsupported",
            "message": "I can only run read-only analytics for your signed-in tenant. SQL, writes, and cross-tenant queries are not allowed.",
        }

    metrics: list[str] = []
    for metric, kws in METRIC_KEYWORDS.items():
        if any(kw in lower for kw in kws):
            metrics.append(metric)

    if not metrics:
        if any(w in lower for w in ["best", "top", "worst", "perform"]):
            return {
                "status": "clarify",
                "message": "Which metric should I rank by? Try specifying ROAS, revenue, spend, conversions, CPA, or CTR.",
            }
        metrics = ["spend", "revenue", "roas"]

    if "device" in lower:
        dimension = "device"
    elif "publisher" in lower or "channel" in lower:
        dimension = "publisher"
    elif any(w in lower for w in ["daily", "trend", "over time", "by day", "by date"]):
        dimension = "date"
    else:
        dimension = "campaign"

    publisher = None
    if "google" in lower and "meta" not in lower:
        publisher = "google"
    elif "meta" in lower and "google" not in lower:
        publisher = "meta"

    ref_today = date.fromisoformat(req.today) if req.today else date.today()
    days_match = re.search(r"last\s+(\d{1,3})\s+days?", lower)
    if days_match:
        days = max(1, min(366, int(days_match.group(1))))
        date_from = ref_today - timedelta(days=days - 1)
    elif "this month" in lower:
        date_from = ref_today.replace(day=1)
    else:
        date_from = ref_today - timedelta(days=29)

    limit_match = re.search(r"(?:top|bottom|first|last)\s+(\d{1,2})", lower)
    limit = max(1, min(50, int(limit_match.group(1)))) if limit_match else 10
    direction = "asc" if any(w in lower for w in ["worst", "lowest", "bottom", "cheapest"]) else "desc"

    primary = metrics[0]
    pub_text = f" on {publisher}" if publisher else ""
    interpretation = (
        f"Showing {', '.join(metrics)} by {dimension}{pub_text} "
        f"from {date_from.isoformat()} to {ref_today.isoformat()} "
        f"(sorted by {primary} {direction}, limit {limit})."
    )

    return {
        "status": "ok",
        "interpretation": interpretation,
        "spec": {
            "metrics": metrics[:5],
            "dimension": dimension,
            "dateRange": {"from": date_from.isoformat(), "to": ref_today.isoformat()},
            "publisher": publisher,
            "sort": {"metric": primary, "dir": direction},
            "limit": limit,
        },
    }
