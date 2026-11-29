Feature: Ingestion
  A sync request is queued by the API, fetched by the worker in publisher shape,
  staged, and merged exactly once. Only a tenant administrator may queue one.

  Scenario Outline: Only a tenant administrator may queue a sync
    Given the database is seeded with Northwind Media and Bluepeak Agency
    When I sign in as <email> and POST a sync for the Northwind google source from 2026-11-16 to 2026-11-22
    Then the response status is <status>

    Examples:
      | email                  | status |
      | viewer@northwind.test  | 403    |
      | analyst@northwind.test | 403    |
      | admin@bluepeak.test    | 404    |

  Scenario: A sync merges real rows and bumps the data version
    Given the database is seeded with Northwind Media and Bluepeak Agency
    When I sign in as admin@northwind.test and POST a sync for the Northwind google source from 2026-11-16 to 2026-11-22
    Then the response status is 202
    When I run the ingestion for the queued batch
    Then the batch reports 252 inserted rows
    And the tenant data version is 1
    And the stored spend for the batch range is positive

  Scenario: Replaying the same range is idempotent
    Given the database is seeded with Northwind Media and Bluepeak Agency
    When I sign in as admin@northwind.test and POST a sync for the Northwind google source from 2026-10-01 to 2026-10-07
    And I run the ingestion for the queued batch
    And I record the data version and stored spend
    And I queue and run the same range again
    Then the replayed batch reports 252 duplicate rows
    And the data version and stored spend did not change
