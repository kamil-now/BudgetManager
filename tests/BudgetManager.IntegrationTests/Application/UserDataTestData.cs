using System.Text.Json;
using System.Text.Json.Nodes;
using BudgetManager.Application.Commands;

namespace BudgetManager.IntegrationTests.Application;

public static class UserDataTestData
{
    /// <summary>
    /// A file of format version 1 as it was released. It is never regenerated from the code, so an accidental change of the format fails a test.
    /// </summary>
    public const string VersionOne = """
        {
          "formatVersion": 1,
          "exportedAt": "2026-12-25T18:00:00+00:00",
          "user": { "name": "Jane Doe", "email": "jane@example.com" },
          "data": {
            "preferences": {
              "theme": "dark",
              "dateFormat": "dd.MM.yyyy",
              "defaultCurrency": "EUR",
              "favoriteCurrencies": ["EUR", "USD"],
              "language": "en",
              "dashboard": {
                "columns": [
                  { "width": 25, "panels": [{ "name": "accounts", "height": 40 }, { "name": "budgets", "height": 60 }] },
                  { "width": 75, "panels": [{ "name": "transactions", "height": 100 }] }
                ]
              }
            },
            "ledgers": [
              {
                "name": "Home",
                "accounts": [
                  {
                    "id": 1,
                    "name": "Bank",
                    "archived": false,
                    "initialBalance": { "amount": 100.00, "currency": "EUR", "title": null, "createdAt": "2026-10-01T08:00:00+00:00" },
                    "incomes": [
                      {
                        "amount": 3000.00,
                        "currency": "EUR",
                        "date": "2026-11-02T00:00:00+00:00",
                        "title": "Salary",
                        "createdAt": "2026-11-02T09:15:00.123456+00:00",
                        "allocation": {
                          "steps": [
                            { "fund": 2, "type": "fixed", "value": 900.00 },
                            { "fund": 3, "type": "percent", "value": 10.00 },
                            { "fund": 1, "type": "remainder", "value": null }
                          ],
                          "amounts": [
                            { "fund": 2, "amount": 900.00 },
                            { "fund": 3, "amount": 210.00 },
                            { "fund": 1, "amount": 1890.00 }
                          ]
                        }
                      },
                      {
                        "amount": 20.00,
                        "currency": "EUR",
                        "date": "2026-11-03T00:00:00+00:00",
                        "title": null,
                        "createdAt": "2026-11-03T10:00:00+00:00",
                        "allocation": null
                      }
                    ],
                    "expenses": [
                      { "amount": 45.50, "currency": "EUR", "date": "2026-11-04T00:00:00+00:00", "title": "Groceries", "createdAt": "2026-11-04T17:30:00+00:00", "fund": 1 },
                      { "amount": 5.00, "currency": "EUR", "date": "2026-11-05T00:00:00+00:00", "title": "Card fee", "createdAt": "2026-11-05T07:00:00+00:00", "fund": null }
                    ]
                  },
                  {
                    "id": 2,
                    "name": "Dollars",
                    "archived": false,
                    "initialBalance": { "amount": 500.00, "currency": "USD", "title": null, "createdAt": "2026-10-01T08:00:00+00:00" },
                    "incomes": [],
                    "expenses": []
                  },
                  { "id": 3, "name": "Wallet", "archived": false, "initialBalance": null, "incomes": [], "expenses": [] },
                  { "id": 4, "name": "Wallet", "archived": true, "initialBalance": null, "incomes": [], "expenses": [] }
                ],
                "budgets": [
                  {
                    "name": "Household",
                    "funds": [
                      { "id": 1, "name": "Food", "archived": false },
                      { "id": 2, "name": "Rent", "archived": false }
                    ]
                  },
                  {
                    "name": "Plans",
                    "funds": [{ "id": 3, "name": "Savings", "archived": false }]
                  }
                ],
                "transfers": [
                  { "from": 1, "to": 3, "amount": 200.00, "currency": "EUR", "date": "2026-11-06T00:00:00+00:00", "title": "Cash", "createdAt": "2026-11-06T12:00:00+00:00" }
                ],
                "exchanges": [
                  {
                    "from": 1,
                    "to": 2,
                    "sold": { "amount": 100.00, "currency": "EUR" },
                    "bought": { "amount": 108.50, "currency": "USD" },
                    "date": "2026-11-07T00:00:00+00:00",
                    "title": null,
                    "createdAt": "2026-11-07T12:00:00+00:00"
                  }
                ],
                "initialAllocations": [
                  {
                    "currency": "EUR",
                    "title": null,
                    "createdAt": "2026-10-01T08:00:00+00:00",
                    "steps": [{ "fund": 1, "type": "fixed", "value": 100.00 }],
                    "amounts": [{ "fund": 1, "amount": 100.00 }]
                  },
                  {
                    "currency": "USD",
                    "title": null,
                    "createdAt": "2026-10-01T08:00:00+00:00",
                    "steps": [{ "fund": 3, "type": "fixed", "value": 500.00 }],
                    "amounts": [{ "fund": 3, "amount": 500.00 }]
                  }
                ],
                "allocations": [
                  {
                    "date": "2026-11-08T00:00:00+00:00",
                    "currency": "EUR",
                    "title": "Move to rent",
                    "createdAt": "2026-11-08T12:00:00+00:00",
                    "steps": [
                      { "fund": 1, "type": "fixed", "value": -50.00 },
                      { "fund": 2, "type": "fixed", "value": 50.00 }
                    ],
                    "amounts": [
                      { "fund": 1, "amount": -50.00 },
                      { "fund": 2, "amount": 50.00 }
                    ]
                  }
                ],
                "allocationTemplates": [
                  {
                    "name": "Salary",
                    "steps": [
                      { "fund": 2, "type": "fixed", "value": 900.00 },
                      { "fund": 1, "type": "remainder", "value": null }
                    ]
                  }
                ]
              }
            ]
          }
        }
        """;

    public static string Edit(Action<JsonNode> change)
    {
        var file = JsonNode.Parse(VersionOne)!;
        change(file);
        return file.ToJsonString();
    }

    public static ImportUserDataCommand Command(Action<JsonNode>? change = null)
        => Command(change is null ? VersionOne : Edit(change));

    /// <summary>
    /// Binds a body as the API does.
    /// </summary>
    public static ImportUserDataCommand Command(string json)
        => JsonSerializer.Deserialize<ImportUserDataCommand>(json, JsonSerializerOptions.Web)!;
}
