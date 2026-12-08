using System.Globalization;
using System.Text.Json;

if (args.Length is < 1 or > 2)
{
    await Console.Error.WriteLineAsync(
        "Usage: dotnet run --file scripts/check-coverage.cs -- <Summary.json> [minimum, default 95]"
    );
    return 2;
}

var minimum = args.Length == 2 ? double.Parse(args[1], CultureInfo.InvariantCulture) : 95;

using var document = JsonDocument.Parse(await File.ReadAllTextAsync(args[0]));
var summary = document.RootElement.GetProperty("summary");

(string Name, int Covered, int Total)[] metrics =
[
    ("Lines", Count("coveredlines"), Count("coverablelines")),
    ("Branches", Count("coveredbranches"), Count("totalbranches")),
    ("Methods", Count("coveredmethods"), Count("totalmethods")),
];

var failed = false;
foreach (var (name, covered, total) in metrics)
{
    var percentage = total == 0 ? 100 : covered * 100.0 / total;
    var passed = percentage >= minimum;
    failed |= !passed;
    await Console.Out.WriteLineAsync(
        string.Create(
            CultureInfo.InvariantCulture,
            $"{name, -9} {percentage, 6:F2}% ({covered}/{total}) {(passed ? "OK" : $"below {minimum}%")}"
        )
    );
}

if (failed)
{
    await Console.Error.WriteLineAsync(
        string.Create(
            CultureInfo.InvariantCulture,
            $"Backend coverage is below the {minimum}% minimum."
        )
    );
    return 1;
}

return 0;

int Count(string property) => summary.GetProperty(property).GetInt32();
