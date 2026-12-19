-- Blueprint Designer library export (development use only).
-- Run as a scenario (see run.ps1): once the player exists and the library has had a moment to
-- load, every top-level record of "My blueprints" (LuaPlayer.blueprints) is exported with
-- LuaRecord.export_record(), the game's own string; a book's string holds everything in it.
-- Writes, under script-output/bpd-library/:
--   library.txt  one string per line, in the library's order
--   report.txt   what was exported, and anything skipped (previews, errors)
--   done.txt     written last, so the runner knows it can stop the game

local WAIT_TICKS = 300 -- 5 seconds for the library to load

local function describe(record)
  return string.format("%s \"%s\"", record.type, record.label or "")
end

local function export_library(player)
  local strings, lines, skipped = {}, {}, 0
  local records = player.blueprints
  for i, record in pairs(records) do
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
        lines[#lines + 1] = string.format("%d exported: %s, %d characters", i, describe(record), #result)
      else
        lines[#lines + 1] = string.format("%d skipped: %s failed: %s", i, describe(record), tostring(result))
        skipped = skipped + 1
      end
    end
  end
  helpers.write_file("bpd-library/library.txt", table.concat(strings, "\n") .. "\n", false)
  table.insert(lines, 1, string.format("Exported %d of %d top-level records (%d skipped).", #strings, #strings + skipped, skipped))
  helpers.write_file("bpd-library/report.txt", table.concat(lines, "\n") .. "\n", false)
  helpers.write_file("bpd-library/done.txt", "done\n", false)
end

script.on_event(defines.events.on_tick, function(event)
  if event.tick < WAIT_TICKS then return end
  local player = game.get_player(1)
  if not player then return end
  script.on_event(defines.events.on_tick, nil)
  export_library(player)
end)
