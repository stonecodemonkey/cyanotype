using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Blueprint.GameData;

/// <summary>How an export run ended: the strings file when it worked, else why not; the game's report either way when there is one.</summary>
public sealed record ExportOutcome(string? LibraryFile, string? Failure, string? Report);

/// <summary>
/// The game exports its own library (docs/library-import.md §2.1): the designer writes a scenario, starts Factorio on
/// it with the user's mods, waits for the export, closes the game normally and removes the scenario. The game's
/// "My blueprints" can't be read any other way: it lives in the game's own blueprint-storage file.
/// </summary>
public static class LibraryExport
{
    public const string Name = "blueprint-designer-export";

    public static string ScenarioFolder(string userData) => Path.Combine(userData, "scenarios", Name);
    public static string OutputFolder(string userData) => Path.Combine(userData, "script-output", Name);

    /// <summary>
    /// The scenario's control.lua, the designer's own code: once the player exists and the library has had a moment
    /// to load, every top-level record of "My blueprints" is exported with the game's own export_record (a book's
    /// string holds everything in it), one a line, then a report, then done.txt holding this run's token.
    /// </summary>
    public static string Scenario(string token) => $$"""
        -- Blueprint Designer: exports "My blueprints" for the designer to import, then waits to be closed.
        -- Written by the designer for one run and removed after it.
        local TOKEN = "{{token}}"
        local OUT = "{{Name}}/"
        local WAIT_TICKS = 300 -- 5 seconds for the library to load

        local function describe(record)
          return string.format("%s \"%s\"", record.type, record.label or "")
        end

        local function export_library(player)
          local strings, lines, skipped = {}, {}, 0
          for i, record in pairs(player.blueprints) do
            if not record.valid then
              lines[#lines + 1] = string.format("%d skipped: no longer valid", i)
              skipped = skipped + 1
            elseif record.is_preview then
              lines[#lines + 1] = string.format("%d skipped: %s is a preview (not loaded)", i, describe(record))
              skipped = skipped + 1
            else
              local ok, result = pcall(record.export_record)
              if ok and type(result) == "string" and #result > 0 then
                strings[#strings + 1] = result
                lines[#lines + 1] = string.format("%d exported: %s", i, describe(record))
              else
                lines[#lines + 1] = string.format("%d skipped: %s failed: %s", i, describe(record), tostring(result))
                skipped = skipped + 1
              end
            end
          end
          helpers.write_file(OUT .. "library.txt", table.concat(strings, "\n") .. "\n", false)
          table.insert(lines, 1, string.format("Exported %d of %d top-level records (%d skipped).", #strings, #strings + skipped, skipped))
          helpers.write_file(OUT .. "report.txt", table.concat(lines, "\n") .. "\n", false)
          helpers.write_file(OUT .. "done.txt", TOKEN, false)
        end

        script.on_event(defines.events.on_tick, function(event)
          if event.tick < WAIT_TICKS then return end
          local player = game.get_player(1)
          if not player then return end
          script.on_event(defines.events.on_tick, nil)
          export_library(player)
        end)
        """;

    /// <summary>
    /// Runs the export. <paramref name="status"/> hears what is happening; cancelling closes the game the run started.
    /// Factorio must be closed: the designer never closes a game it didn't start.
    /// </summary>
    public static async Task<ExportOutcome> RunAsync(string installPath, Action<string>? status = null, CancellationToken cancel = default)
    {
        string exe = Path.Combine(installPath, "bin", "x64", "factorio.exe");
        if (!File.Exists(exe)) return new ExportOutcome(null, $"No factorio.exe in {Path.GetDirectoryName(exe)}.", null);
        if (GameCheck.GameRunning()) return new ExportOutcome(null, "Factorio is running. Close it, then try again: the designer never closes it for you.", null);

        string userData = GameCheck.UserDataOf(installPath);
        string scenario = ScenarioFolder(userData), output = OutputFolder(userData);
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        string done = Path.Combine(output, "done.txt");
        try
        {
            // Only these two folders are ever deleted, and both are the designer's own.
            if (Directory.Exists(output)) Directory.Delete(output, recursive: true);
            Directory.CreateDirectory(scenario);
            File.WriteAllText(Path.Combine(scenario, "control.lua"), Scenario(token), new UTF8Encoding(false));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new ExportOutcome(null, $"Couldn't prepare the export: {e.Message}", null);
        }

        Process? process = null;
        try
        {
            var start = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(exe)!,
            };
            start.ArgumentList.Add("--load-scenario");
            start.ArgumentList.Add(Name);
            if (GameCheck.FromSteam(installPath))
            {
                // Without these, a Steam copy restarts itself through Steam and loses the command line.
                start.Environment["SteamAppId"] = GameCheck.SteamAppId;
                start.Environment["SteamGameId"] = GameCheck.SteamAppId;
            }
            status?.Invoke("Starting Factorio…");
            process = Process.Start(start);
            if (process is null) return new ExportOutcome(null, "Factorio didn't start.", null);
            status?.Invoke("Factorio is exporting your library…");

            var deadline = DateTime.UtcNow.AddMinutes(3);
            while (true)
            {
                if (ReadToken(done) == token) break;
                if (process.HasExited)
                    return new ExportOutcome(null, $"Factorio closed before the export was written (code {process.ExitCode}).", Report(output));
                if (DateTime.UtcNow > deadline)
                    return new ExportOutcome(null, "Factorio didn't export within 3 minutes. It probably stopped at a dialog before the export ran, "
                        + "such as a mod that failed to load or an update prompt. Start Factorio once by hand, clear the dialog, close it, and try again.", Report(output));
                await Task.Delay(500, cancel);
            }
            await Task.Delay(1000, CancellationToken.None); // the files written just before done.txt are flushed
            string library = Path.Combine(output, "library.txt");
            return File.Exists(library)
                ? new ExportOutcome(library, null, Report(output))
                : new ExportOutcome(null, "The export finished but wrote no library.txt.", Report(output));
        }
        catch (OperationCanceledException)
        {
            return new ExportOutcome(null, "Cancelled: nothing was imported.", null);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return new ExportOutcome(null, $"Couldn't start Factorio: {e.Message}", null);
        }
        finally
        {
            if (process is not null)
            {
                status?.Invoke("Closing Factorio…");
                await CloseAsync(process);
                process.Dispose();
            }
            try
            {
                if (Directory.Exists(scenario)) Directory.Delete(scenario, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // gone next run
        }
    }

    /// <summary>Closes the game as a player would; stops it only if it hasn't closed 30 s later (a forced stop makes the next launch rebuild its sprite cache).</summary>
    private static async Task CloseAsync(Process process)
    {
        try
        {
            if (process.HasExited) return;
            process.CloseMainWindow();
            using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            try
            {
                await process.WaitForExitAsync(wait.Token);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill();
            }
        }
        catch (InvalidOperationException) { } // already gone
    }

    private static string? ReadToken(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
        catch (IOException)
        {
            return null; // still being written
        }
    }

    private static string? Report(string output)
    {
        try
        {
            string path = Path.Combine(output, "report.txt");
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (IOException)
        {
            return null;
        }
    }
}
