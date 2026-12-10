#:package Nextorm.Extensions.OpenCode@2.3.2
#:package Nextorm.Extensions.Sqlite@1.0.2
#:package System.CommandLine@3.0.0
#:property TargetFramework=net11.0
#:property PublishAot=false
#:property NuGetAudit=false
using System.CommandLine;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Diagnostics;
using System.Globalization;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using NextORM.Core;
using NextORM.Sqlite;
using Nextorm.Extensions.OpenCode;
using Nextorm.Extensions.Sqlite;
using SQLitePCL;

internal static class ArchiveCli
{
    private const string ApprovedSchema = "4691357e3ec59703504c5b6d3095f884e1eadb222804a540306a4f6df19169b0";

    public static Task<int> Main(string[] args) => RunAsync(args, ApprovedSchema);

    internal static async Task<int> RunAsync(string[] args, string approvedSchema)
    {
        if (args is ["--", .. var forwarded])
        {
            args = forwarded;
        }
        var parsed = CreateCommand(approvedSchema).Parse(args);

        using var cancel = new CancellationTokenSource();
        ConsoleCancelEventHandler handler = (_, evt) =>
        {
            evt.Cancel = true;
            cancel.Cancel();
        };
        Console.CancelKeyPress += handler;
        try
        {
            // Keep Ctrl+C cooperative; don't force-exit while SQLite is closing its transaction.
            var exitCode = await parsed.InvokeAsync(
                new InvocationConfiguration { ProcessTerminationTimeout = null }, cancel.Token);
            return parsed.Errors.Count == 0 ? exitCode : 2;
        }
        finally
        {
            Console.CancelKeyPress -= handler;
        }
    }

    private static async Task<int> ExecuteAsync(Options options, string approvedSchema, CancellationToken ct)
    {
        using var log = new ArchiveLog(options.Action != "plan" && !Console.IsErrorRedirected);
        try
        {
            if (!OperatingSystem.IsLinux())
            {
                throw new InvalidOperationException("This archiver requires Linux file permissions and lsof.");
            }
            options = options with
            {
                Source = await CanonicalPathAsync(options.Source, ct),
                Archive = await CanonicalPathAsync(options.Archive, ct),
                LogFile = await CanonicalPathAsync(options.LogFile, ct),
            };
            await ValidateLogPathAsync(options, ct);
            log.Open(options.LogFile);
            log.Write($"Starting {options.Action}; log file: {options.LogFile}");
            if (!File.Exists(options.Source))
            {
                throw new FileNotFoundException($"Source database does not exist: {options.Source}");
            }
            if (options.Source == options.Archive ||
                (File.Exists(options.Archive) && await SameFileAsync(options, ct)))
            {
                throw new InvalidOperationException("Source and archive must be different files.");
            }
            if (File.Exists(options.Archive) && (File.GetUnixFileMode(options.Archive) & (UnixFileMode)0x3F) != 0)
            {
                throw new InvalidOperationException("Archive must be private (chmod 600).");
            }
            if (options.Action != "compact")
            {
                log.Write($"Cutoff (exclusive): {options.Cutoff:yyyy-MM-dd'T'HH:mm:sszzz}", summary: options.Action == "plan");
            }
            if (options.Action == "compact")
            {
                log.ReportProgress(0);
            }
            await new Archive(options, approvedSchema, log, ct).RunAsync();
            log.Write($"Finished {options.Action}.");
            if (options.Action == "compact")
            {
                log.ReportProgress(100);
            }
            log.EndProgress();
            return 0;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
            InvalidOperationException or SqliteException or OperationCanceledException or System.ComponentModel.Win32Exception)
        {
            if (ct.IsCancellationRequested)
            {
                log.Write("Archive interrupted; committed batches are not undone.", error: true);
                return 130;
            }
            var message = error is OperationCanceledException or SqliteException { SqliteErrorCode: raw.SQLITE_INTERRUPT }
                ? "SQLite time budget exceeded."
                : error.Message;
            log.Write($"Archive stopped: {message}", error: true);
            return 1;
        }
    }

    private static RootCommand CreateCommand(string approvedSchema)
    {
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".local", "share", "opencode");
        var source = new Option<string>("--source")
        {
            Description = "Path to the OpenCode database.",
            HelpName = "PATH",
            Recursive = true,
            DefaultValueFactory = _ => Path.Combine(data, "opencode.db"),
        };
        var archive = new Option<string>("--archive")
        {
            Description = "Path to the archive database.",
            HelpName = "PATH",
            Recursive = true,
            DefaultValueFactory = _ => Path.Combine(data, "opencode-archive-nextorm.sqlite3"),
        };
        var logFile = new Option<string>("--log-file")
        {
            Description = "Append timestamped progress and errors to this file.",
            HelpName = "PATH",
            Recursive = true,
            DefaultValueFactory = _ => Path.Combine(data, "opencode-db-archive.log"),
        };
        var before = new Option<DateOnly?>("--before")
        {
            Description = "Select sessions before local midnight on this date. Defaults to 30 days ago.",
            HelpName = "YYYY-MM-DD",
            Recursive = true,
            Arity = ArgumentArity.ExactlyOne,
            CustomParser = result =>
            {
                if (result.Tokens.Count == 1 && DateOnly.TryParseExact(result.Tokens[0].Value,
                    "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                {
                    return day;
                }
                result.AddError("--before must be YYYY-MM-DD.");
                return null;
            },
        };
        var limit = IntOption("--limit", "COUNT", "Maximum session IDs per batch. A family stays together.", 100, int.MaxValue);
        var seconds = IntOption("--seconds", "SECONDS", "SQLite time budget per phase, from 1 to 3600 seconds.", 60, 3600);
        var all = new Option<bool>("--all") { Description = "Repeat until all eligible families are moved or none fits." };
        var root = new RootCommand("Archive inactive OpenCode sessions. Stop OpenCode and other clients before any action except plan.")
        {
            source, archive, logFile, before, limit, seconds,
        };
        Add("plan", "List eligible sessions without changing either database.");
        Add("copy", "Copy and verify one batch without removing source rows.");
        Add("prune", "Verify a committed batch, then remove it from the source.");
        Add("move", "Copy, verify, and remove one batch.");
        Add("compact", "Run an offline full VACUUM and truncate the WAL.");
        return root;

        static Option<int> IntOption(string name, string helpName, string description, int fallback, int max) =>
            new(name)
            {
                Description = description,
                HelpName = helpName,
                Recursive = true,
                DefaultValueFactory = _ => fallback,
                CustomParser = result =>
                {
                    if (result.Tokens.Count == 1 && int.TryParse(result.Tokens[0].Value,
                        NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 1 && n <= max)
                    {
                        return n;
                    }
                    result.AddError($"{name} requires an integer from 1 to {max}.");
                    return fallback;
                },
            };

        void Add(string action, string description)
        {
            var command = new Command(action, description);
            if (action == "move")
            {
                command.Options.Add(all);
            }
            command.SetAction((result, ct) =>
            {
                var cutoff = result.GetValue(before) is { } date
                    ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local))
                    : DateTimeOffset.UtcNow.AddDays(-30);
                var options = new Options(action, result.GetRequiredValue(source), result.GetRequiredValue(archive),
                    result.GetRequiredValue(logFile), cutoff, result.GetValue(limit), result.GetValue(seconds),
                    action == "move" && result.GetValue(all));
                return ExecuteAsync(options, approvedSchema, ct);
            });
            root.Subcommands.Add(command);
        }
    }

    private static async Task<string> CanonicalPathAsync(string path, CancellationToken ct)
    {
        var result = await RunProcessAsync("/usr/bin/realpath", ["-m", "--", path], ct);
        return result.Code == 0 && result.Error.Length == 0
            ? result.Output.TrimEnd('\n')
            : throw new IOException($"Cannot resolve path: {path}");
    }

    private static async Task<bool> SameFileAsync(Options options, CancellationToken ct)
    {
        var result = await RunProcessAsync("/usr/bin/stat",
            ["-Lc", "%d:%i", "--", options.Source, options.Archive], ct);
        var ids = result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (result.Code != 0 || result.Error.Length != 0 || ids.Length != 2)
        {
            throw new IOException("Could not compare the source and archive file identities.");
        }
        return ids[0] == ids[1];
    }

    private static async Task ValidateLogPathAsync(Options options, CancellationToken ct)
    {
        var protectedPaths = new[] { options.Source, options.Archive }
            .SelectMany(path => new[] { path, $"{path}-wal", $"{path}-shm", $"{path}-journal" }).ToArray();
        const string conflict = "The log file must differ from the databases and their SQLite sidecar files.";
        if (protectedPaths.Contains(options.LogFile, StringComparer.Ordinal))
        {
            throw new InvalidOperationException(conflict);
        }
        if (!File.Exists(options.LogFile))
        {
            return;
        }
        var existing = protectedPaths.Where(File.Exists).ToArray();
        var stat = await RunProcessAsync("/usr/bin/stat",
            ["-Lc", "%f %d:%i", "--", options.LogFile, .. existing], ct);
        var entries = stat.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var logEntry = entries.FirstOrDefault()?.Split(' ', 2);
        if (stat.Code != 0 || stat.Error.Length != 0 || entries.Length != existing.Length + 1 ||
            logEntry is not [var mode, var identity] ||
            !int.TryParse(mode, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var bits))
        {
            throw new IOException("Could not verify the log file.");
        }
        if ((bits & 0xf000) != 0x8000)
        {
            throw new IOException("The log path must refer to a regular file.");
        }
        if (entries.Skip(1).Any(entry => entry.EndsWith($" {identity}", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(conflict);
        }
    }

    internal static async Task<(int Code, string Output, string Error)> RunProcessAsync(
        string file, string[] args, CancellationToken ct)
    {
        var start = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }
        using var process = Process.Start(start) ?? throw new IOException($"Cannot start {file}.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            return (process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
            ct.ThrowIfCancellationRequested();
            throw new IOException($"{Path.GetFileName(file)} exceeded its 5-second budget.");
        }
    }
}

internal sealed record Options(string Action, string Source, string Archive, string LogFile, DateTimeOffset Cutoff,
    int Limit, int Seconds, bool All);

internal sealed class ArchiveLog(bool showProgress) : IDisposable
{
    private StreamWriter? _file;
    private string? _progressLine;

    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    internal void Open(string path)
    {
        if (Path.GetDirectoryName(path) is { } parent)
        {
            Directory.CreateDirectory(parent);
        }
        _file = new StreamWriter(path, new UTF8Encoding(false), new FileStreamOptions
        {
            Mode = FileMode.Append,
            Access = FileAccess.Write,
            Share = FileShare.Read,
            UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
        });
    }

    internal void ReportProgress(int percent) => DrawProgress(percent, $"{percent,3}%");

    internal void ReportSessions(int completed, int pending, int total, bool finished = false)
    {
        if (!showProgress)
        {
            return;
        }
        var percent = finished ? 100m : total == 0 ? 0m :
            Math.Min(99.99m, decimal.Truncate(10_000m * ((long)completed + pending) / total) / 100);
        var pendingSuffix = pending > 0 ? $" (+{pending:N0})" : "";
        DrawProgress((int)percent, $"{percent,6:F2}%  {completed:N0}/{total:N0}{pendingSuffix}");
    }

    private void DrawProgress(int percent, string caption)
    {
        if (!showProgress)
        {
            return;
        }
        const int width = 24;
        var filled = percent * width / 100;
        var line = $"[{new string('█', filled)}{new string('░', width - filled)}] {caption}";
        if (line != _progressLine)
        {
            Console.Error.Write($"\r{line.PadRight(_progressLine?.Length ?? 0)}");
            _progressLine = line;
        }
    }

    internal void EndProgress()
    {
        if (_progressLine is not null)
        {
            Console.Error.WriteLine();
            _progressLine = null;
        }
    }

    internal void Write(string message, bool error = false, bool summary = false)
    {
        var line = Format(message);
        if (error)
        {
            EndProgress();
            Console.Error.WriteLine(line);
        }
        else if (summary)
        {
            Console.Out.WriteLine(line);
        }
        try
        {
            _file?.WriteLine(line);
            _file?.Flush();
        }
        catch (IOException ex)
        {
            EndProgress();
            Console.Error.WriteLine(Format($"Could not write to the log file; console output continues: {ex.Message}"));
            Dispose();
        }
    }

    public void Dispose()
    {
        var file = _file;
        _file = null;
        try
        {
            file?.Dispose();
        }
        catch (IOException ex)
        {
            EndProgress();
            Console.Error.WriteLine(Format($"Could not close the log file: {ex.Message}"));
        }
    }

    private static string Format(string message) =>
        string.Create(CultureInfo.InvariantCulture, $"{DateTimeOffset.Now:yyyy-MM-dd'T'HH:mm:ss.fffzzz} {message.ReplaceLineEndings(" ")}");
}

internal sealed class Archive(Options options, string approvedSchema, ArchiveLog log, CancellationToken stop)
{
    // Foreign-key order: insert referenced rows before their dependants.
    private static readonly Table[] Tables =
    [
        Map<Project>("project", "id", "project", source => row =>
            SqlFunctions.Sql.@in(row.Id!, source.Context.From<ProjectKey>().Select(k => k.Id))),
        Map<ProjectDirectory>("project_directory", "project_id", "project", source => row =>
            SqlFunctions.Sql.@in(row.ProjectId!, source.Context.From<ProjectKey>().Select(k => k.Id))),
        Map<Worktree>("worktree", "project_id", "project", source => row =>
            SqlFunctions.Sql.@in(row.ProjectId!, source.Context.From<ProjectKey>().Select(k => k.Id))),
        Map<Workspace>("workspace", "id", "workspace", source => row =>
            SqlFunctions.Sql.@in(row.Id!, source.Context.From<WorkspaceKey>().Select(k => k.Id))),
        Map<InstructionBlob>("instruction_blob"),
        Map<Session>("session", "id", filter: source => row =>
            SqlFunctions.Sql.@in(row.Id!, source.Context.From<CopyKey>().Select(k => k.Id))),
        Map<Message>("message", "session_id", filter: source => row =>
            SqlFunctions.Sql.@in(row.SessionId, source.Context.From<CopyKey>().Select(k => k.Id))),
        // The legacy foreign key cascades by message_id, not the redundant session_id,
        // so parts are picked through their owning message (nested @in works since 1.1.5, nextorm#491).
        Map<Part>("part", "session_id", filter: source => row =>
            SqlFunctions.Sql.@in(row.MessageId!, source.Context.From<Message>()
                .Where(message => SqlFunctions.Sql.@in(message.SessionId!, source.Context.From<CopyKey>().Select(k => k.Id)))
                .Select(message => message.Id!))),
        Map<Todo>("todo", "session_id", filter: source => row =>
            SqlFunctions.Sql.@in(row.SessionId, source.Context.From<CopyKey>().Select(k => k.Id))),
        Map<SessionShare>("session_share", "session_id", filter: source => row =>
            SqlFunctions.Sql.@in(row.SessionId!, source.Context.From<CopyKey>().Select(k => k.Id))),
        Map<SessionV2>("session_v2", "id", filter: source => row =>
            SqlFunctions.Sql.@in(row.Id!, source.Context.From<CopyKey>().Select(k => k.Id))),
        Map<SessionMessage>("session_message", "session_id", filter: source => row =>
            SqlFunctions.Sql.@in(row.SessionId!, source.Context.From<CopyKey>().Select(k => k.Id))),
        Map<SessionPart>("session_part", "session_id", filter: source => row =>
            SqlFunctions.Sql.@in(row.SessionId!, source.Context.From<CopyKey>().Select(k => k.Id))),
        Map<SessionInbox>("session_inbox", "session_id", filter: source => row =>
            SqlFunctions.Sql.@in(row.SessionId!, source.Context.From<CopyKey>().Select(k => k.Id))),
        Map<InstructionEntry>("instruction_entry", "session_id", filter: source => row =>
            SqlFunctions.Sql.@in(row.SessionId!, source.Context.From<CopyKey>().Select(k => k.Id))),
        Map<InstructionState>("instruction_state", "session_id", filter: source => row =>
            SqlFunctions.Sql.@in(row.SessionId!, source.Context.From<CopyKey>().Select(k => k.Id))),
        Map<EventSequence>("event_sequence", "aggregate_id", filter: source => row =>
            SqlFunctions.Sql.@in(row.AggregateId!, source.Context.From<CopyKey>().Select(k => k.Id))),
        Map<Event>("event", "aggregate_id", filter: source => row =>
            SqlFunctions.Sql.@in(row.AggregateId!, source.Context.From<CopyKey>().Select(k => k.Id))),
        Map<Blob>("blob", "hash", "hash", source => row =>
            SqlFunctions.Sql.@in(row.Hash!, source.Context.From<HashKey>().Select(k => k.Id))),
        Map<BlobRef>("blob_ref", "session_id", filter: source => row =>
            SqlFunctions.Sql.@in(row.SessionId!, source.Context.From<CopyKey>().Select(k => k.Id))),
    ];
    private static readonly HashSet<string> TableNames = Tables.Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
    private static readonly Table[] SessionTables = Tables.Where(t => t.Target == "pick").ToArray();
    private static readonly Table[] VerifiedTables = Tables.Where(t => t.Target is "pick" or "hash").ToArray();
    private int _sessionTotal;
    private int _sessionsDone;
    private readonly HashSet<string> _pendingCopies = new(StringComparer.Ordinal);

    private void FinishSessions() => log.ReportSessions(_sessionsDone, 0, _sessionsDone, finished: true);

    internal async Task RunAsync()
    {
        switch (options.Action)
        {
            case "plan":
                await PlanAsync(copying: false);
                break;
            case "copy":
                _sessionsDone = await CopyAsync();
                FinishSessions();
                break;
            case "prune":
                _sessionsDone = (await PruneAsync()).Ids.Count;
                FinishSessions();
                break;
            case "compact":
                await CompactAsync();
                break;
            case "move":
                while (true)
                {
                    await CopyAsync();
                    var batch = await PruneAsync();
                    _sessionsDone += batch.Ids.Count;
                    _pendingCopies.ExceptWith(batch.Ids);
                    var remaining = batch.Eligible - batch.Ids.Count;
                    log.Write($"Eligible session IDs remaining: {remaining:N0}");
                    if (!options.All)
                    {
                        FinishSessions();
                        return;
                    }
                    var remainingWithinLimit = batch.EligibleWithinLimit - batch.Ids.Count;
                    if (remainingWithinLimit == 0)
                    {
                        if (remaining > 0)
                        {
                            log.Write($"Skipped {remaining:N0} session IDs in families larger than --limit {options.Limit:N0}.");
                        }
                        FinishSessions();
                        return;
                    }
                    if (batch.Ids.Count == 0)
                    {
                        throw new InvalidOperationException(
                            "No eligible family fits this batch; run plan with the same --before and review --limit.");
                    }
                    log.ReportSessions(_sessionsDone, _pendingCopies.Count, _sessionTotal);
                    await Task.Delay(TimeSpan.FromSeconds(2), stop);
                }
        }
    }

    private async Task<Batch> PlanAsync(bool copying)
    {
        using var budget = Phase();
        using var source = new Db(options.Source, SqliteOpenMode.ReadOnly, budget.Token);
        var hasArchive = File.Exists(options.Archive);
        if (hasArchive)
        {
            await AttachArchiveAsync(source);
        }
        using var tx = source.Begin(deferred: true);
        var schema = SourceSchema(source);
        if (hasArchive && copying)
        {
            hasArchive = ReadSchema(source, "archive").Count != 0;
        }
        if (hasArchive)
        {
            VerifyArchiveSchema(source, "archive", schema);
        }
        return await PickBatchAsync(source, hasArchive, deleting: false);
    }

    private async Task<int> CopyAsync()
    {
        await RequireOfflineAsync();
        var batch = await PlanAsync(copying: true);
        _sessionTotal = options.All ? _sessionsDone + batch.EligibleWithinLimit :
            batch.MoveIds?.Count ?? batch.Ids.Count;
        log.ReportSessions(_sessionsDone, _pendingCopies.Count, _sessionTotal);
        await RequireOfflineAsync();
        if (batch.Ids.Count > 0)
        {
            log.Write("Copy: writing batch to archive.");
        }
        using (var budget = Phase())
        using (var source = new Db(options.Source, SqliteOpenMode.ReadOnly, budget.Token))
        {
            using var sourceTx = source.Begin(deferred: true);
            var schema = SourceSchema(source);
            CreatePrivateArchive();
            using var archive = new Db(options.Archive, SqliteOpenMode.ReadWrite, budget.Token);
            if (archive.Query("PRAGMA main.journal_mode", row => row.GetString(0)).Single() != "delete")
            {
                throw new InvalidOperationException("Archive must use DELETE journal mode.");
            }
            await archive.ExecuteRawAsync("PRAGMA main.synchronous=EXTRA");
            using var archiveTx = archive.Begin(deferred: false);
            if (ReadSchema(archive, "main").Count == 0)
            {
                foreach (var item in ArchiveObjects(schema).OrderBy(item => item.Kind != "table"))
                {
                    await archive.ExecuteRawAsync(item.Sql);
                }
            }
            VerifyArchiveSchema(archive, "main", schema);
            if (batch.Ids.Count > 0)
            {
                await CreateTargetsAsync(source, batch.Ids);
                await VerifyPartOwnershipAsync(source);
                await source.Context.CreateEmptyTempTable("keys_copy", [("id", typeof(string))], "id",
                    withoutRowId: true, source.Token);
                foreach (var table in Tables.Where(table => table.Target != "pick"))
                {
                    await table.Copy(source, archive, log);
                }
                var counts = new long[SessionTables.Length];
                // Change the read filter, never the transaction boundary: the whole batch commits together.
                foreach (var id in batch.Ids)
                {
                    await source.Context.CreateDeleteBuilder<CopyKey>().All().DeleteAsync(source.Token);
                    await source.Context.CreateInsertBuilder<CopyKey>().Values(new CopyKey { Id = id })
                        .InsertAsync(source.Token);
                    for (var i = 0; i < SessionTables.Length; i++)
                    {
                        counts[i] += await SessionTables[i].Copy(source, archive, log);
                    }
                    if (batch.MoveIds is null || batch.MoveIds.Contains(id))
                    {
                        _pendingCopies.Add(id);
                        log.ReportSessions(_sessionsDone, _pendingCopies.Count, _sessionTotal);
                    }
                }
                for (var i = 0; i < SessionTables.Length; i++)
                {
                    LogCopied(SessionTables[i].Name, counts[i], log);
                }
            }
            budget.Token.ThrowIfCancellationRequested();
            archiveTx.Commit();
        }
        if (batch.Ids.Count == 0)
        {
            log.Write("No eligible batch.");
            return 0;
        }
        log.Write("Copy: archive transaction committed; verifying batch.");
        using var verifyBudget = Phase();
        using var verify = new Db(options.Source, SqliteOpenMode.ReadOnly, verifyBudget.Token);
        await AttachArchiveAsync(verify);
        using var verifyTx = verify.Begin(deferred: true);
        VerifyArchiveSchema(verify, "archive", SourceSchema(verify));
        await CreateTargetsAsync(verify, batch.Ids);
        await VerifyPartOwnershipAsync(verify);
        await VerifyRowsAsync(verify);
        log.Write($"Archive committed and verified: {new FileInfo(options.Archive).Length:N0} bytes; source read-only");
        return batch.Ids.Count;
    }

    private async Task<Batch> PruneAsync()
    {
        await RequireOfflineAsync();
        using var budget = Phase();
        using var source = new Db(options.Source, SqliteOpenMode.ReadWrite, budget.Token);
        await UseExclusiveWritesAsync(source);
        await AttachArchiveAsync(source);
        using var tx = source.Begin(deferred: false);
        VerifyArchiveSchema(source, "archive", SourceSchema(source));
        var batch = await PickBatchAsync(source, hasArchive: true, deleting: true);
        if (options.Action == "prune")
        {
            _sessionTotal = batch.Ids.Count;
            log.ReportSessions(0, 0, batch.Ids.Count);
        }
        if (batch.Ids.Count == 0)
        {
            log.Write("No eligible batch.");
            return batch;
        }
        log.Write("Prune: verifying batch before deletion.");
        await CreateTargetsAsync(source, batch.Ids);
        await VerifyPartOwnershipAsync(source);
        await VerifyRowsAsync(source);
        log.Write("Prune: removing verified batch from source.");
        var db = source.Context;
        var sequences = await db.CreateDeleteBuilder<EventSequence>()
            .Where(row => SqlFunctions.Sql.@in(row.AggregateId!, db.From<PickedKey>().Select(key => key.Id)))
            .DeleteAsync(budget.Token);
        log.Write($"event_sequence: {sequences:N0} rows removed from source (before commit)");
        var v2 = await db.CreateDeleteBuilder<SessionV2>()
            .Where(row => SqlFunctions.Sql.@in(row.Id!, db.From<PickedKey>().Select(key => key.Id)))
            .DeleteAsync(budget.Token);
        log.Write($"session_v2: {v2:N0} rows removed from source (before commit)");
        var v1 = await db.CreateDeleteBuilder<Session>()
            .Where(row => SqlFunctions.Sql.@in(row.Id!, db.From<PickedKey>().Select(key => key.Id)))
            .DeleteAsync(budget.Token);
        log.Write($"session: {v1:N0} rows removed from source (before commit)");
        // Keep the orphan lookup and deletes in the same write transaction.
        var orphaned = await db.From<HashKey>()
            .LeftJoin(db.From<BlobRef>(), (key, reference) => key.Id == reference.Hash)
            .Where(row => row.Item2.Hash == null)
            .Select(row => row.Item1.Id)
            .ToListAsync(budget.Token);
        foreach (var hashes in orphaned.Chunk(256))
        {
            await db.CreateDeleteBuilder<Blob>()
                .Where(blob => SqlFunctions.Sql.@in(blob.Hash!, hashes))
                .DeleteAsync(budget.Token);
        }
        budget.Token.ThrowIfCancellationRequested();
        tx.Commit();
        source.Stats("source after committed removal", log);
        return batch;
    }

    private async Task CompactAsync()
    {
        await RequireOfflineAsync();
        using var budget = Phase();
        using var source = new Db(options.Source, SqliteOpenMode.ReadWrite, budget.Token);
        await UseExclusiveWritesAsync(source);
        using (var tx = source.Begin(deferred: false))
        {
            SourceSchema(source);
            source.Stats("source before", log);
            tx.Commit();
        }
        Checkpoint(source);
        log.ReportProgress(33);
        log.Write("Compact: running VACUUM.");
        await source.ExecuteRawAsync("VACUUM");
        log.ReportProgress(66);
        Checkpoint(source);
        source.Stats("source after", log);
    }

    private CancellationTokenSource Phase()
    {
        var budget = CancellationTokenSource.CreateLinkedTokenSource(stop);
        budget.CancelAfter(TimeSpan.FromSeconds(options.Seconds));
        return budget;
    }

    private async Task RequireOfflineAsync()
    {
        var files = new[] { options.Source, options.Source + "-wal", options.Source + "-shm" }.Where(File.Exists);
        var result = await ArchiveCli.RunProcessAsync("/usr/bin/lsof", ["-t", "--", .. files], stop);
        if (!string.IsNullOrWhiteSpace(result.Output))
        {
            throw new InvalidOperationException("The source is open; stop OpenCode and other SQLite clients first.");
        }
        if (result.Code != 1 || !string.IsNullOrWhiteSpace(result.Error))
        {
            throw new InvalidOperationException("Could not verify that nobody has the source open.");
        }
    }

    private void CreatePrivateArchive()
    {
        if (!File.Exists(options.Archive) && OperatingSystem.IsLinux())
        {
            using var file = File.Open(options.Archive, new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
            });
        }
    }

    private async Task AttachArchiveAsync(Db db)
    {
        if (!File.Exists(options.Archive))
        {
            throw new InvalidOperationException("No committed archive file.");
        }
        var uri = Db.FileUri(options.Archive) + "?mode=ro";
        await db.ExecuteRawAsync("ATTACH DATABASE $path AS archive", new ProcedureParameter("path", uri));
        db.RequireReadOnly("archive");
    }

    private static async Task UseExclusiveWritesAsync(Db source)
    {
        await source.ExecuteRawAsync("PRAGMA main.locking_mode=EXCLUSIVE");
        await source.ExecuteRawAsync("PRAGMA main.synchronous=FULL");
    }

    private static void Checkpoint(Db source)
    {
        if (source.Query("PRAGMA main.wal_checkpoint(TRUNCATE)", row => row.GetInt64(0)).Single() != 0)
        {
            throw new InvalidOperationException("WAL checkpoint was blocked.");
        }
    }

    private async Task<Batch> PickBatchAsync(Db source, bool hasArchive, bool deleting)
    {
        var isPlan = options.Action == "plan";
        source.Stats("source before", log, summary: isPlan);
        var db = source.Context;
        // Both databases have these tables; an unqualified name resolves to the source.
        var known = hasArchive
            ? (await db.From<SessionV2>().WithDatabase("archive").Select(row => row.Id!)
                .Union(db.From<Session>().WithDatabase("archive").Select(row => row.Id!))
                .ToListAsync(source.Token)).ToHashSet(StringComparer.Ordinal)
            : [];
        var families = await FamiliesAsync(source, options.Cutoff.ToUnixTimeMilliseconds());
        var eligible = families.Sum(group => group.Count);
        log.Write($"Eligible: {eligible:N0} session IDs in {families.Count:N0} families; {known.Count:N0} distinct IDs in the archive",
            summary: isPlan);
        var oversized = families.Select(group => group.Count).Where(count => count > options.Limit).ToArray();
        var eligibleWithinLimit = eligible - oversized.Sum();
        if (oversized.Length > 0)
        {
            log.Write($"Above --limit {options.Limit:N0}: {oversized.Length:N0} families; smallest {oversized.Min():N0}, largest {oversized.Max():N0} session IDs",
                summary: isPlan);
        }
        var ids = options.Action == "plan" ? [] : SelectIds(families, known, deleting, options.Limit);
        if (ids.Count != 0)
        {
            log.Write($"Batch: {ids.Count:N0} session IDs");
        }
        HashSet<string>? moveIds = null;
        if (options.Action == "move" && !options.All && !deleting)
        {
            // A resumed move can prune previously archived sessions before newly copied ones.
            known.UnionWith(ids);
            moveIds = SelectIds(families, known, deleting: true, options.Limit).ToHashSet(StringComparer.Ordinal);
        }
        return new Batch(eligible, eligibleWithinLimit, ids, moveIds);
    }

    private static List<string> SelectIds(List<List<string>> families, HashSet<string> known, bool deleting, int limit)
    {
        var ids = new List<string>();
        foreach (var family in families)
        {
            var inArchive = family.Count(known.Contains);
            if (deleting ? inArchive != family.Count : inArchive == family.Count)
            {
                continue;
            }
            if (!deleting && inArchive != 0)
            {
                throw new InvalidOperationException("A session family has changed since copying; review the archive.");
            }
            if (family.Count <= limit - ids.Count)
            {
                ids.AddRange(family);
            }
        }
        return ids;
    }

    private static async Task<List<List<string>>> FamiliesAsync(Db source, long cutoff)
    {
        var db = source.Context;
        var current = db.From<SessionV2>().Select(row => new SessionLink(row.Id!, row.ParentId, row.ForkSessionId,
            row.TimeUpdated >= cutoff || (row.TimeViewed ?? 0) >= cutoff || row.TimeBusy != null ||
            row.TimeSuspended != null || row.TimeCompacting != null || row.ShareUrl != null));
        var legacy = db.From<Session>().Select(row => new SessionLink(row.Id!, row.ParentId, null,
            row.TimeUpdated >= cutoff || row.TimeCompacting != null || row.ShareUrl != null));
        var sessions = await current.UnionAll(legacy).ToListAsync(source.Token);
        var links = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var row in sessions)
        {
            links.TryAdd(row.Id, new HashSet<string>(StringComparer.Ordinal));
        }
        var blocked = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in sessions)
        {
            if (row.Keep)
            {
                blocked.Add(row.Id);
            }
            foreach (var relative in new[] { row.Parent, row.Fork })
            {
                if (relative is not null && links.TryGetValue(relative, out var reverse))
                {
                    links[row.Id].Add(relative);
                    reverse.Add(row.Id);
                }
            }
        }
        var excluded = db.From<SessionInbox>().Select(row => (string?)row.SessionId)
            .Union(db.From<SessionShare>().Select(row => row.SessionId))
            .Union(db.From<EventSequence>().Where(row => row.OwnerId != null).Select(row => row.AggregateId))
            .Union(db.From<Automation>().Select(row => row.SessionId))
            .Union(db.From<Job>().Select(row => (string?)row.SessionId))
            .Union(db.From<Job>().Select(row => row.ChildSessionId));
        blocked.UnionWith((await excluded.ToListAsync(source.Token)).OfType<string>());
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var eligible = new List<List<string>>();
        foreach (var id in links.Keys.OrderBy(Hash, StringComparer.Ordinal))
        {
            if (!seen.Add(id))
            {
                continue;
            }
            var family = new List<string> { id };
            for (var i = 0; i < family.Count; i++)
            {
                foreach (var relative in links[family[i]])
                {
                    if (seen.Add(relative))
                    {
                        family.Add(relative);
                    }
                }
            }
            if (!family.Any(blocked.Contains))
            {
                family.Sort(StringComparer.Ordinal);
                eligible.Add(family);
            }
        }
        return eligible;
    }

    private static List<SchemaObject> ReadSchema(Db db, string schema) =>
        new SqliteRepositoryContext(db.Context).Schema
            .WithDatabase(schema)
            .ToList()
            .Where(row => row.Column4 is not null && !row.Column1.StartsWith("sqlite_", StringComparison.Ordinal))
            .OrderBy(row => row.Column0, StringComparer.Ordinal)
            .ThenBy(row => row.Column1, StringComparer.Ordinal)
            .Select(row => new SchemaObject(row.Column0, row.Column1, row.Column2, row.Column4!))
            .ToList();

    private List<SchemaObject> SourceSchema(Db source)
    {
        var schema = ReadSchema(source, "main");
        // Preserve the exact compact ASCII JSON used for the Python driver's schema fingerprint.
        var ddl = "[" + string.Join(",", schema.Select(s =>
            $"[{JsonString(s.Kind)},{JsonString(s.Name)},{JsonString(s.Table)},{JsonString(s.Sql)}]")) + "]";
        var digest = Hash(ddl).ToLowerInvariant();
        if (digest != approvedSchema)
        {
            throw new InvalidOperationException($"OpenCode schema changed ({digest}); review before archiving.");
        }
        return schema;
    }

    private static string JsonString(string value)
    {
        var json = new StringBuilder(value.Length + 2).Append('"');
        foreach (var c in value)
        {
            json.Append(c switch
            {
                '"' => "\\\"", '\\' => "\\\\", '\b' => "\\b", '\f' => "\\f",
                '\n' => "\\n", '\r' => "\\r", '\t' => "\\t",
                < ' ' or > '~' => $"\\u{(int)c:x4}",
                _ => c.ToString(),
            });
        }
        return json.Append('"').ToString();
    }

    private static IEnumerable<SchemaObject> ArchiveObjects(IEnumerable<SchemaObject> schema) =>
        schema.Where(item => TableNames.Contains(item.Table));

    private static void VerifyArchiveSchema(Db db, string alias, IEnumerable<SchemaObject> schema)
    {
        if (!ReadSchema(db, alias).SequenceEqual(ArchiveObjects(schema)))
        {
            throw new InvalidOperationException("Archive schema differs from the reviewed source subset.");
        }
    }

    private static async Task CreateTargetsAsync(Db source, IEnumerable<string> ids)
    {
        foreach (var name in new[] { "pick", "project", "workspace", "hash" })
        {
            await source.Context.CreateEmptyTempTable($"keys_{name}", [("id", typeof(string))], "id",
                withoutRowId: true, source.Token);
        }
        await InsertKeysAsync("pick", ids.Select(id => new ArchiveKey(id)));
        var db = source.Context;
        var current = db.From<PickedKey>().CrossJoin(db.From<SessionV2>())
            .Where(row => row.Item1.Id == row.Item2.Id)
            .Select(row => new ProjectWorkspace(row.Item2.ProjectId, row.Item2.WorkspaceId));
        var legacy = db.From<PickedKey>().CrossJoin(db.From<Session>())
            .Where(row => row.Item1.Id == row.Item2.Id)
            .Select(row => new ProjectWorkspace(row.Item2.ProjectId, row.Item2.WorkspaceId));
        var locations = (await current.ToListAsync(source.Token))
            .Concat(await legacy.ToListAsync(source.Token));
        await InsertKeysAsync("project", UniqueKeys(locations.Select(row => row.Project)));
        await InsertKeysAsync("workspace", UniqueKeys(locations.Select(row => row.Workspace)));

        var hashes = await db.From<PickedKey>().CrossJoin(db.From<BlobRef>())
            .Where(row => row.Item1.Id == row.Item2.SessionId)
            .Select(row => row.Item2.Hash).ToListAsync(source.Token);
        await InsertKeysAsync("hash", UniqueKeys(hashes));

        static IEnumerable<ArchiveKey> UniqueKeys(IEnumerable<string?> values) =>
            values.OfType<string>().Distinct(StringComparer.Ordinal).Select(value => new ArchiveKey(value));

        Task<int> InsertKeysAsync(string name, IEnumerable<ArchiveKey> keys) =>
            source.Context.CreateBulkInsertBuilder<ArchiveKey>(options => options
                    .Mode(BulkInsertMode.Portable).TargetKind(BulkInsertTargetKind.LocalTemporary)
                    .Table("temp", $"keys_{name}").MaxBatchSize(256))
                .Values(keys).BulkInsertAsync(source.Token);
    }

    private static async Task<List<Dictionary<string, object?>>> FilteredRowsAsync(
        Db source, Table table, string alias, IReadOnlyCollection<string> columns)
    {
        var db = source.Context;
        var untyped = ((IDataContext)db).From(table.Name).WithDatabase(alias);
        EntityBuilder<TableAlias> filtered;
        if (table.Name == "part")
        {
            // The legacy foreign key cascades by message_id, not the redundant session_id.
            filtered = untyped.Where(t => SqlFunctions.Sql.@in(t["message_id"].AsString!,
                db.From<Message>().WithDatabase(alias)
                    .Where(message => SqlFunctions.Sql.@in(message.SessionId!, db.From<PickedKey>().Select(k => k.Id)))
                    .Select(message => message.Id!)));
        }
        else if (table.Target == "hash")
        {
            var column = table.Column!;
            filtered = untyped.Where(t => SqlFunctions.Sql.@in(t[column].AsString!,
                db.From<HashKey>().Select(k => k.Id)));
        }
        else
        {
            var column = table.Column!;
            filtered = untyped.Where(t => SqlFunctions.Sql.@in(t[column].AsString!,
                db.From<PickedKey>().Select(k => k.Id)));
        }
        var rows = await filtered.BindEntity<DynamicRow>(columns).ToListAsync(source.Token);
        return rows.Select(row => row.Columns).ToList();
    }

    private static bool RowsEqual(
        List<Dictionary<string, object?>> left, List<Dictionary<string, object?>> right, string[] keys)
    {
        if (left.Count != right.Count)
        {
            return false;
        }
        var rightByKey = new Dictionary<string, Dictionary<string, object?>>(right.Count, StringComparer.Ordinal);
        foreach (var row in right)
        {
            rightByKey[RowKey(row, keys)] = row;
        }
        return left.All(row => rightByKey.TryGetValue(RowKey(row, keys), out var other) && ColumnsEqual(row, other));

        static string RowKey(Dictionary<string, object?> row, string[] keys) =>
            string.Join("\u001f", keys.Select(key => KeyComponent(row[key])));

        static string KeyComponent(object? value) => value switch
        {
            null => "<null>",
            byte[] bytes => Convert.ToHexString(bytes),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "<null>",
        };

        static bool ColumnsEqual(Dictionary<string, object?> left, Dictionary<string, object?> right) =>
            left.Count == right.Count && left.All(pair =>
                right.TryGetValue(pair.Key, out var other) && ValueEqual(pair.Value, other));

        static bool ValueEqual(object? left, object? right) => (left, right) switch
        {
            (null, null) => true,
            (byte[] leftBytes, byte[] rightBytes) => leftBytes.AsSpan().SequenceEqual(rightBytes),
            _ => Equals(left, right),
        };
    }

    private static async Task VerifyPartOwnershipAsync(Db source)
    {
        var db = source.Context;
        var wrongOwner = db.From<PickedKey>()
            .CrossJoin(db.From<SessionMessage>())
            .CrossJoin(db.From<SessionPart>())
            .Where(row => row.Item2.SessionId == row.Item1.Id && row.Item3.MessageId == row.Item2.Id &&
                SqlFunctions.Sql.is_distinct_from(row.Item3.SessionId, row.Item2.SessionId))
            .Select(row => row.Item1.Id);
        if (await db.From(wrongOwner).AnyAsync(source.Token))
        {
            throw new InvalidOperationException("Cross-session part detected; nothing deleted.");
        }
    }

    private async Task VerifyRowsAsync(Db source)
    {
        // Compare every physical column, including those that aren't part of an entity mapping:
        // read the picked rows from both databases as dynamic rows and compare them by primary key.
        var catalog = new SqliteRepositoryContext(source.Context);
        foreach (var table in VerifiedTables)
        {
            var tableNames = new[] { table.Name };
            var physical = catalog.TableXinfo
                .Where(column => tableNames.Contains(column.TableArgument))
                .ToList()
                .OrderBy(column => column.Column0)
                .ToList();
            var columns = physical.Select(column => column.Column1).ToArray();
            var keys = physical.Where(column => column.Column5 > 0)
                .OrderBy(column => column.Column5)
                .Select(column => column.Column1)
                .ToArray();
            if (keys.Length == 0)
            {
                throw new InvalidOperationException($"Missing primary key on {table.Name}.");
            }
            var main = await FilteredRowsAsync(source, table, "main", columns);
            var archive = await FilteredRowsAsync(source, table, "archive", columns);
            if (!RowsEqual(main, archive, keys))
            {
                throw new InvalidOperationException($"{table.Name} differs from the committed archive; nothing deleted.");
            }
        }
        // Every blob referenced by a picked session's instruction state must exist in both
        // databases with identical content. The check runs on a fresh context: preparing a
        // correlated TVF chain on an already-used context fails in NextORM 1.1.5 (the render
        // frame loses the second json_each's slot), and by verification time this script's
        // context has prepared many queries.
        using var verifyDb = source.FreshContext();
        if (await verifyDb.From<InstructionState>()
            .CrossJoin(i => SqlFunctions.Sqlite.json_each(SqlFunctions.Sqlite.json_array(
                SqlFunctions.Sqlite.json(i.InitialValues),
                SqlFunctions.Sqlite.json(i.CurrentValues))))
            .CrossJoin(row => SqlFunctions.Sqlite.json_each(row.Item2.Value))
            .CrossJoin(verifyDb.From<PickedKey>())
            .LeftJoin(verifyDb.From<InstructionBlob>(), (row, blob) => blob.Hash == row.Item3.Value)
            .LeftJoin(verifyDb.From<InstructionBlob>().WithDatabase("archive"),
                (row, blob) => blob.Hash == row.Item3.Value)
            .Where(row => row.Item1.SessionId == row.Item4.Id &&
                (row.Item5.Hash == null || row.Item6.Hash == null ||
                    SqlFunctions.Sql.is_distinct_from(row.Item5.Value, row.Item6.Value)))
            .AnyAsync(source.Token))
        {
            throw new InvalidOperationException("Referenced instructions differ from the archive; nothing deleted.");
        }
    }

    private static Table Map<TRow>(string name, string? column = null, string? target = null,
        Func<Db, Expression<Func<TRow, bool>>>? filter = null)
    {
        target ??= column is null ? null : "pick";
        var shared = target != "pick";
        return new Table(name, column, target, async (source, archive, log) =>
        {
            var query = source.Context.From<TRow>();
            if (filter is not null)
            {
                query = query.Where(filter(source));
            }
            var rows = query.Select(row => row).ToAsyncEnumerable(source.Token);
            var bulk = archive.Context.CreateBulkInsertBuilder<TRow>(options =>
            {
                var configured = options.Mode(BulkInsertMode.Portable).MaxBatchSize(16);
                return shared ? configured.IgnoreDuplicates() : configured;
            });
            var count = await bulk.Values(ReportCopyProgressAsync(rows, name, log, source.Token))
                .BulkInsertAsync(archive.Token);
            if (shared)
            {
                LogCopied(name, count, log);
            }
            return count;
        });
    }

    private static void LogCopied(string name, long count, ArchiveLog log)
    {
        if (count != 0)
        {
            log.Write($"NextORM {name}: {count:N0} rows inserted (before commit).");
        }
    }

    private static async IAsyncEnumerable<TRow> ReportCopyProgressAsync<TRow>(
        IAsyncEnumerable<TRow> rows, string table, ArchiveLog log,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        var read = 0L;
        await foreach (var row in rows.WithCancellation(ct))
        {
            if (++read % 64 == 0 && clock.ElapsedMilliseconds >= 5_000)
            {
                log.Write($"Copy: {table}: {read:N0} rows read (before commit).");
                clock.Restart();
            }
            yield return row;
        }
    }

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private sealed record Table(string Name, string? Column, string? Target, Func<Db, Db, ArchiveLog, Task<int>> Copy);
    private sealed record Batch(int Eligible, int EligibleWithinLimit, List<string> Ids, HashSet<string>? MoveIds);
    private sealed record SchemaObject(string Kind, string Name, string Table, string Sql);
    private sealed record SessionLink(string Id, string? Parent, string? Fork, bool Keep);
    private sealed record ProjectWorkspace(string? Project, string? Workspace);

    // Generated NextORM metadata must be able to reference these types in Native AOT.
    internal sealed record ArchiveKey([property: Column("id")] string Id);
    [Table("keys_pick", Schema = "temp")]
    internal sealed record PickedKey([property: Column("id")] string Id);
    [Table("keys_copy", Schema = "temp")]
    internal sealed class CopyKey
    {
        [Key, Column("id")] public string Id { get; set; } = null!;
    }
    [Table("keys_project", Schema = "temp")]
    internal sealed class ProjectKey
    {
        [Key, Column("id")] public string Id { get; set; } = null!;
    }
    [Table("keys_workspace", Schema = "temp")]
    internal sealed class WorkspaceKey
    {
        [Key, Column("id")] public string Id { get; set; } = null!;
    }
    [Table("keys_hash", Schema = "temp")]
    internal sealed record HashKey([property: Column("id")] string Id);

    // Bound to an untyped source by FilteredRowsAsync: every physical column lands in the store.
    internal sealed class DynamicRow
    {
        [DynamicColumns] public Dictionary<string, object?> Columns { get; set; } = new();
    }
}

internal sealed class Db : IDisposable
{
    private readonly SqliteConnection _connection;
    private SqliteTransaction? _transaction;

    internal Db(string path, SqliteOpenMode mode, CancellationToken token)
    {
        Token = token;
        token.ThrowIfCancellationRequested();
        _connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            // Enable SQLite URI handling so an attached file can specify mode=ro.
            DataSource = FileUri(path), Mode = mode, Pooling = false,
            DefaultTimeout = 1, ForeignKeys = true,
        }.ToString());
        try
        {
            _connection.Open();
            // Microsoft.Data.Sqlite's async API still steps SQLite synchronously.
            raw.sqlite3_progress_handler(_connection.Handle!, 2000,
                state => ((CancellationToken)state!).IsCancellationRequested ? 1 : 0, token);
            Context = new SqliteDataContext(_connection, new DataContextBuilder().UseQuotedIdentifiers());
            using var setup = Context.ExecuteRaw("PRAGMA trusted_schema=OFF; PRAGMA cache_size=-32768");
        }
        catch
        {
            _connection.Dispose();
            throw;
        }
    }

    internal SqliteDataContext Context { get; }
    internal CancellationToken Token { get; }

    internal static string FileUri(string path) =>
        "file:" + string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

    internal SqliteTransaction Begin(bool deferred)
    {
        Token.ThrowIfCancellationRequested();
        _transaction = _connection.BeginTransaction(deferred);
        ((ITransactionManager)Context).UseTransaction(_transaction);
        return _transaction;
    }

    // A throwaway context over the same connection (which it does not dispose), enlisted in the
    // ambient transaction when there is one. Used by VerifyRowsAsync (see the comment there).
    internal SqliteDataContext FreshContext()
    {
        var context = new SqliteDataContext(_connection, new DataContextBuilder().UseQuotedIdentifiers());
        if (_transaction is not null)
        {
            ((ITransactionManager)context).UseTransaction(_transaction);
        }
        return context;
    }

    internal void RequireReadOnly(string alias)
    {
        if (raw.sqlite3_db_readonly(_connection.Handle!, alias) != 1)
        {
            throw new InvalidOperationException($"Expected {alias} to be attached read-only.");
        }
    }

    internal async Task ExecuteRawAsync(string sql, params ProcedureParameter[] parameters)
    {
        Token.ThrowIfCancellationRequested();
        await using var result = await Context.ExecuteRawAsync(sql, parameters, Token);
    }

    internal List<T> Query<T>(string sql, Func<SqliteDataReader, T> map,
        params (string Name, object Value)[] parameters)
    {
        using var command = Command(sql);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }
        using var rows = command.ExecuteReader();
        var result = new List<T>();
        while (rows.Read())
        {
            Token.ThrowIfCancellationRequested();
            result.Add(map(rows));
        }
        return result;
    }

    internal void Stats(string label, ArchiveLog log, bool summary = false)
    {
        var pages = Query("PRAGMA main.page_count", row => row.GetInt64(0)).Single();
        var size = Query("PRAGMA main.page_size", row => row.GetInt64(0)).Single();
        var free = Query("PRAGMA main.freelist_count", row => row.GetInt64(0)).Single();
        log.Write($"{label}: {pages * size:N0} bytes; {free * size:N0} bytes on freelist", summary: summary);
    }

    public void Dispose()
    {
        try
        {
            Context.Dispose();
        }
        finally
        {
            _connection.Dispose();
        }
    }

    private SqliteCommand Command(string sql)
    {
        Token.ThrowIfCancellationRequested();
        var command = _connection.CreateCommand();
        command.CommandText = sql;
        if (_transaction?.Connection is not null)
        {
            command.Transaction = _transaction;
        }
        return command;
    }
}

// Legacy tables still present in the OpenCode schema for pre-V2 databases.
// The current Nextorm.Extensions.OpenCode package no longer generates these models,
// so the archiver keeps its own copies here.
[Table("session")]
internal sealed class Session
{
    [Key, Column("id", Order = 0, TypeName = "TEXT")] public string? Id { get; set; }
    [Column("project_id", Order = 1, TypeName = "TEXT")] public string ProjectId { get; set; } = null!;
    [Column("workspace_id", Order = 2, TypeName = "TEXT")] public string? WorkspaceId { get; set; }
    [Column("parent_id", Order = 3, TypeName = "TEXT")] public string? ParentId { get; set; }
    [Column("slug", Order = 4, TypeName = "TEXT")] public string Slug { get; set; } = null!;
    [Column("directory", Order = 5, TypeName = "TEXT")] public string Directory { get; set; } = null!;
    [Column("path", Order = 6, TypeName = "TEXT")] public string? Path { get; set; }
    [Column("title", Order = 7, TypeName = "TEXT")] public string Title { get; set; } = null!;
    [Column("version", Order = 8, TypeName = "TEXT")] public string Version { get; set; } = null!;
    [Column("share_url", Order = 9, TypeName = "TEXT")] public string? ShareUrl { get; set; }
    [Column("summary_additions", Order = 10, TypeName = "INTEGER")] public long? SummaryAdditions { get; set; }
    [Column("summary_deletions", Order = 11, TypeName = "INTEGER")] public long? SummaryDeletions { get; set; }
    [Column("summary_files", Order = 12, TypeName = "INTEGER")] public long? SummaryFiles { get; set; }
    [Column("summary_diffs", Order = 13, TypeName = "TEXT")] public string? SummaryDiffs { get; set; }
    [Column("metadata", Order = 14, TypeName = "TEXT")] public string? Metadata { get; set; }
    [Column("cost", Order = 15, TypeName = "REAL")] public double Cost { get; set; }
    [Column("tokens_input", Order = 16, TypeName = "INTEGER")] public long TokensInput { get; set; }
    [Column("tokens_output", Order = 17, TypeName = "INTEGER")] public long TokensOutput { get; set; }
    [Column("tokens_reasoning", Order = 18, TypeName = "INTEGER")] public long TokensReasoning { get; set; }
    [Column("tokens_cache_read", Order = 19, TypeName = "INTEGER")] public long TokensCacheRead { get; set; }
    [Column("tokens_cache_write", Order = 20, TypeName = "INTEGER")] public long TokensCacheWrite { get; set; }
    [Column("revert", Order = 21, TypeName = "TEXT")] public string? Revert { get; set; }
    [Column("permission", Order = 22, TypeName = "TEXT")] public string? Permission { get; set; }
    [Column("agent", Order = 23, TypeName = "TEXT")] public string? Agent { get; set; }
    [Column("model", Order = 24, TypeName = "TEXT")] public string? Model { get; set; }
    [Column("time_created", Order = 25, TypeName = "INTEGER")] public long TimeCreated { get; set; }
    [Column("time_updated", Order = 26, TypeName = "INTEGER")] public long TimeUpdated { get; set; }
    [Column("time_compacting", Order = 27, TypeName = "INTEGER")] public long? TimeCompacting { get; set; }
    [Column("time_archived", Order = 28, TypeName = "INTEGER")] public long? TimeArchived { get; set; }
}

[Table("message")]
internal sealed class Message
{
    [Key, Column("id", Order = 0, TypeName = "TEXT")] public string? Id { get; set; }
    [Column("session_id", Order = 1, TypeName = "TEXT")] public string SessionId { get; set; } = null!;
    [Column("time_created", Order = 2, TypeName = "INTEGER")] public long TimeCreated { get; set; }
    [Column("time_updated", Order = 3, TypeName = "INTEGER")] public long TimeUpdated { get; set; }
    [Column("data", Order = 4, TypeName = "TEXT")] public string Data { get; set; } = null!;
}

[Table("part")]
internal sealed class Part
{
    [Key, Column("id", Order = 0, TypeName = "TEXT")] public string? Id { get; set; }
    [Column("message_id", Order = 1, TypeName = "TEXT")] public string MessageId { get; set; } = null!;
    [Column("session_id", Order = 2, TypeName = "TEXT")] public string SessionId { get; set; } = null!;
    [Column("time_created", Order = 3, TypeName = "INTEGER")] public long TimeCreated { get; set; }
    [Column("time_updated", Order = 4, TypeName = "INTEGER")] public long TimeUpdated { get; set; }
    [Column("data", Order = 5, TypeName = "TEXT")] public string Data { get; set; } = null!;
}

[Table("todo")]
internal sealed class Todo
{
    [Key, Column("session_id", Order = 0, TypeName = "TEXT")] public string SessionId { get; set; } = null!;
    [Column("content", Order = 1, TypeName = "TEXT")] public string Content { get; set; } = null!;
    [Column("status", Order = 2, TypeName = "TEXT")] public string Status { get; set; } = null!;
    [Column("priority", Order = 3, TypeName = "TEXT")] public string Priority { get; set; } = null!;
    [Key, Column("position", Order = 4, TypeName = "INTEGER")] public long Position { get; set; }
    [Column("time_created", Order = 5, TypeName = "INTEGER")] public long TimeCreated { get; set; }
    [Column("time_updated", Order = 6, TypeName = "INTEGER")] public long TimeUpdated { get; set; }
}

[Table("session_share")]
internal sealed class SessionShare
{
    [Key, Column("session_id", Order = 0, TypeName = "TEXT")] public string? SessionId { get; set; }
    [Column("id", Order = 1, TypeName = "TEXT")] public string Id { get; set; } = null!;
    [Column("secret", Order = 2, TypeName = "TEXT")] public string Secret { get; set; } = null!;
    [Column("url", Order = 3, TypeName = "TEXT")] public string Url { get; set; } = null!;
    [Column("time_created", Order = 4, TypeName = "INTEGER")] public long TimeCreated { get; set; }
    [Column("time_updated", Order = 5, TypeName = "INTEGER")] public long TimeUpdated { get; set; }
}
