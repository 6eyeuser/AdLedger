Feature: Tenant isolation
  A signed-in user must never read or write another tenant's rows.

  Scenario: A campaign from another tenant is not visible
    Given the database is seeded with Northwind Media and Bluepeak Agency
    And I am signed in to Northwind Media as an Admin
    And a campaign belongs to Bluepeak Agency
    When I request that campaign
    Then the response status is 404
    And a resource_not_visible warning is logged

  Scenario: A direct query sees only the signed-in tenant
    Given the database is seeded with Northwind Media and Bluepeak Agency
    When the application login queries campaigns as Northwind Media
    Then it sees 6 campaigns for Northwind Media
    And it sees no campaigns for Bluepeak Agency

  Scenario: A cross-tenant insert is rejected by the block predicate
    Given the database is seeded with Northwind Media and Bluepeak Agency
    When the application login inserts a campaign for Bluepeak Agency while set to Northwind Media
    Then SQL Server rejects it with a block predicate error
