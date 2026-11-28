Feature: Access control
  Roles, the signed cookie, the anti-CSRF header and the login rate limit are
  enforced by the API, not by the browser.

  Scenario Outline: The API policies allow only the documented roles
    When the <policy> policy is evaluated for <email>
    Then the decision is <decision>

    Examples:
      | policy       | email                  | decision |
      | CanSync      | viewer@northwind.test  | deny     |
      | CanExport    | viewer@northwind.test  | deny     |
      | CanAssistant | viewer@northwind.test  | deny     |
      | CanExport    | analyst@northwind.test | allow    |
      | CanAssistant | analyst@northwind.test | allow    |
      | CanSync      | analyst@northwind.test | deny     |
      | CanSync      | admin@northwind.test   | allow    |

  Scenario: The profile reports the signed-in user
    Given the database is seeded with Northwind Media and Bluepeak Agency
    When I sign in as admin@northwind.test and request my profile
    Then the profile names admin@northwind.test with role Admin

  Scenario: An anonymous request is refused
    Given the database is seeded with Northwind Media and Bluepeak Agency
    When I request my profile without signing in
    Then the response status is 401

  Scenario: A tampered session cookie is refused
    Given the database is seeded with Northwind Media and Bluepeak Agency
    When I send a request with a tampered session cookie
    Then the response status is 401

  Scenario: A state-changing request without the header is refused
    Given the database is seeded with Northwind Media and Bluepeak Agency
    When I sign in without the X-Requested-With header
    Then the response status is 400

  Scenario: Repeated failed sign-ins are rate limited
    Given the database is seeded with Northwind Media and Bluepeak Agency
    When I attempt six wrong-password sign-ins
    Then the first five attempts are rejected with 401
    And the sixth attempt is rejected with 429
