using System.Text;
using System.Text.Json;

Console.OutputEncoding = Encoding.UTF8;
if (args.Length != 1 || args[0] is "-h" or "--help")
{
    Console.WriteLine("dotnet run -- costs.json");
    return args.Length == 1 ? 0 : 2;
}

try
{
    using var file = File.OpenRead(args[0]);
    var costs = JsonSerializer.Deserialize<int[][]>(file);
    if (costs is not { Length: >= 1 and <= 250 } ||
        costs[0] is not { Length: >= 1 and <= 500 } first ||
        costs.Length > first.Length ||
        costs.Any(row => row is null || row.Length != first.Length))
        throw new InvalidDataException("Нужна прямоугольная матрица. Допустимы до 250 задач и 500 исполнителей.");

    var result = Assignment.Find(costs);
    Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions(JsonSerializerOptions.Web)
    {
        WriteIndented = true
    }));
    return 0;
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or
                              ArgumentException or InvalidDataException or JsonException)
{
    Console.Error.WriteLine($"Ошибка назначения — {error.Message}");
    return 1;
}

sealed record Match(int Task, int Worker, int Cost);
sealed record Result(long TotalCost, Match[] Matches);

static class Assignment
{
    public static Result Find(int[][] costs)
    {
        var tasks = costs.Length;
        var workers = costs[0].Length;
        var taskPotential = new long[tasks + 1];
        var workerPotential = new long[workers + 1];
        var matched = new int[workers + 1];
        var previous = new int[workers + 1];

        for (var task = 1; task <= tasks; task++)
        {
            matched[0] = task;
            var currentWorker = 0;
            var smallest = Enumerable.Repeat(long.MaxValue, workers + 1).ToArray();
            var visited = new bool[workers + 1];

            do
            {
                visited[currentWorker] = true;
                var currentTask = matched[currentWorker];
                var delta = long.MaxValue;
                var nextWorker = 0;
                for (var worker = 1; worker <= workers; worker++)
                {
                    if (visited[worker])
                        continue;

                    var reduced = (long)costs[currentTask - 1][worker - 1]
                        - taskPotential[currentTask] - workerPotential[worker];
                    if (reduced < smallest[worker])
                    {
                        smallest[worker] = reduced;
                        previous[worker] = currentWorker;
                    }
                    if (smallest[worker] < delta)
                    {
                        delta = smallest[worker];
                        nextWorker = worker;
                    }
                }

                for (var worker = 0; worker <= workers; worker++)
                {
                    if (visited[worker])
                    {
                        taskPotential[matched[worker]] += delta;
                        workerPotential[worker] -= delta;
                    }
                    else
                    {
                        smallest[worker] -= delta;
                    }
                }
                currentWorker = nextWorker;
            } while (matched[currentWorker] != 0);

            // Alternate assignments along the path to the free worker.
            while (currentWorker != 0)
            {
                var parent = previous[currentWorker];
                matched[currentWorker] = matched[parent];
                currentWorker = parent;
            }
        }

        var matches = new Match[tasks];
        for (var worker = 1; worker <= workers; worker++)
        {
            var task = matched[worker];
            if (task > 0)
                matches[task - 1] = new Match(task, worker, costs[task - 1][worker - 1]);
        }
        return new Result(matches.Sum(match => (long)match.Cost), matches);
    }
}
