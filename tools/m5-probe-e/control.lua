-- Blueprint Designer M5 stage E probe (development use only): docs/m5-schedules.md §11, E1. Run as a scenario
-- (see run.ps1). Builds short tracks with one train each on lab tiles, edits their schedules through LuaSchedule,
-- and exports blueprints. Writes under script-output/bpd-m5-probe-e/:
--   results.txt  one record a line, by its first word:
--                BP   <case> <string>   an exported blueprint
--                READ <case> <json>     a schedule read back through the API (records, interrupts, group)
--                NOTE ..., ERR <label> <error>
--   done.txt     written last

local OUT = "bpd-m5-probe-e/"
local lines = {}
local scratch, surface
local trains = {}       -- k -> locomotive
local platforms = {}    -- k -> { platform, hub }

local function log(text) lines[#lines + 1] = text end
local function note(text) log("NOTE " .. text) end
local function json(t) return helpers.table_to_json(t) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end
local function flush() helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end

local function create(spec)
  spec.force = spec.force or "player"
  local e = surface.create_entity(spec)
  if not e then error("could not create " .. spec.name) end
  return e
end

local TYPES = { "time", "full", "empty", "not_empty", "item_count", "circuit", "inactivity", "robots_inactive",
  "fluid_count", "passenger_present", "passenger_not_present", "fuel_item_count_all", "fuel_item_count_any",
  "fuel_full", "destination_full_or_no_path", "request_satisfied", "request_not_satisfied", "all_requests_satisfied",
  "any_request_not_satisfied", "any_request_zero", "any_planet_import_zero", "specific_destination_full",
  "specific_destination_not_full", "at_station", "not_at_station", "damage_taken" }

-- ---- Exports ----

local function export_area(case, surf, area)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surf, force = "player", area = area, include_station_names = true,
    include_trains = true, include_fuel = false, always_include_tiles = false })
  local ok, text = pcall(stack.export_stack)
  log("BP " .. case .. " " .. (ok and text or ("failed: " .. tostring(text))))
end

local function track_area(k) local y = 11 + 10 * k; return { { -1, y - 4 }, { 62, y + 4 } } end
local function export_trains(case, ks)
  local minY, maxY = 1e9, -1e9
  for _, k in ipairs(ks) do local a = track_area(k); minY = math.min(minY, a[1][2]); maxY = math.max(maxY, a[2][2]) end
  export_area(case, surface, { { -1, minY }, { 62, maxY } })
end

local function read(case, sch)
  local ok, err = pcall(function()
    log("READ " .. case .. " " .. json({ group = sch.group, records = sch.get_records() or {}, interrupts = sch.get_interrupts() or {} }))
  end)
  if not ok then log("ERR read " .. case .. " " .. tostring(err)) end
end

local function sched(k) return trains[k].train.get_schedule() end

-- ---- Setup ----

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 32, 100 }, 6)
  surface.force_generate_chunk_requests()
  local box = { { -10, -10 }, { 80, 240 } }
  for _, e in pairs(surface.find_entities(box)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = box })
  local tiles = {}
  for x = -10, 79 do for y = -10, 239 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
  surface.always_day = true
end

-- One straight east track per k, a stop near its east end named S<k>, and a locomotive with a cargo wagon.
local function build_train(k)
  local y = 11 + 10 * k
  for x = 1, 59, 2 do create({ name = "straight-rail", position = { x, y }, direction = 4 }) end
  local st = create({ name = "train-stop", position = { 51, y + 2 }, direction = 4 })
  st.backer_name = "S" .. k
  local loco = create({ name = "locomotive", position = { 30, y }, orientation = 0.25 })
  create({ name = "cargo-wagon", position = { 23, y }, orientation = 0.25 })
  trains[k] = loco
end

local function build_platform(k)
  local p = game.forces.player.create_space_platform({ name = "Probe " .. k, planet = "nauvis",
    starter_pack = "space-platform-starter-pack" })
  platforms[k] = { platform = p }
end

local function finish_platforms()
  for k, rec in pairs(platforms) do
    try("starter pack " .. k, function()
      local hub = rec.platform.apply_starter_pack()
      rec.hub = hub or rec.platform.hub
    end)
  end
end

local function export_hub(case, k)
  local rec = platforms[k]
  if not (rec and rec.hub) then log("ERR hub " .. case .. " no hub"); return end
  local p = rec.hub.position
  export_area(case, rec.hub.surface, { { p.x - 6, p.y - 6 }, { p.x + 6, p.y + 6 } })
end

-- ---- Item 1: defaults of each condition type, in a record, in an interrupt target, as interrupt conditions ----

local function defaults_for(case, sch, exporter)
  -- one record per type, each added fresh with add_wait_condition
  for i, t in ipairs(TYPES) do
    try(case .. " record " .. t, function()
      sch.add_record({ station = "D-" .. t })
      sch.add_wait_condition({ schedule_index = sch.get_record_count() }, 1, t)
    end)
  end
  -- a record added with no conditions
  try(case .. " bare record", function() sch.add_record({ station = "Bare" }) end)
  -- an interrupt with one target; every type added fresh to that target
  try(case .. " target", function()
    sch.add_interrupt({ name = "Probe target", targets = { { station = "T" } } })
    for _, t in ipairs(TYPES) do
      try(case .. " target " .. t, function()
        local n = sch.get_wait_condition_count({ interrupt_index = 1, schedule_index = 1 }) or 0
        sch.add_wait_condition({ interrupt_index = 1, schedule_index = 1 }, n + 1, t)
      end)
    end
  end)
  -- an interrupt with a bare target
  try(case .. " bare target", function() sch.add_interrupt({ name = "Probe bare target", targets = { { station = "T2" } } }) end)
  -- interrupt conditions written with the type only
  for _, t in ipairs(TYPES) do
    try(case .. " interrupt " .. t, function() sch.add_interrupt({ name = "C-" .. t, conditions = { { type = t } } }) end)
  end
  read(case, sch)
  exporter()
end

-- ---- Item 4: wildcards in a circuit condition ----

local function wildcards(k)
  local sch = sched(k)
  sch.add_record({ station = "W" })
  for i, w in ipairs({ "signal-everything", "signal-anything", "signal-each" }) do
    try("wildcard " .. w, function()
      sch.add_wait_condition({ schedule_index = 1 }, i, "circuit")
      sch.change_wait_condition({ schedule_index = 1 }, i, { type = "circuit", compare_type = "and",
        condition = { first_signal = { type = "virtual", name = w }, comparator = ">", constant = 0 } })
    end)
  end
  -- and as the second signal
  try("wildcard second", function()
    sch.add_wait_condition({ schedule_index = 1 }, 4, "circuit")
    sch.change_wait_condition({ schedule_index = 1 }, 4, { type = "circuit", compare_type = "and",
      condition = { first_signal = { type = "virtual", name = "signal-A" }, comparator = ">",
        second_signal = { type = "virtual", name = "signal-everything" } } })
  end)
  read("wildcards", sch)
  export_trains("wildcards", { k })
end

-- ---- A schedule to paste ----

local function fill(sch, tag)
  sch.add_record({ station = tag .. "-load", wait_conditions = { { type = "full" } } })
  sch.add_record({ station = tag .. "-unload", wait_conditions = { { type = "empty" }, { type = "time", ticks = 600, compare_type = "or" } } })
  sch.add_interrupt({ name = tag .. "-refuel", conditions = { { type = "fuel_item_count_any",
    condition = { first_signal = { type = "item", name = "coal" }, comparator = "<", constant = 10 } } },
    targets = { { station = tag .. "-fuel", wait_conditions = { { type = "inactivity", ticks = 120 } } } } })
end

-- ---- Phases ----

local phase = {}

phase[30] = function()
  game.forces.player.research_all_technologies()
  scratch = game.create_inventory(1)
  try("god", function() game.players[1].set_controller({ type = defines.controllers.god }) end)
  try("prepare", prepare)
  for _, k in ipairs({ 1, 2, 3, 4 }) do try("platform " .. k, build_platform, k) end
end

phase[60] = function()
  for k = 1, 16 do try("train " .. k, build_train, k) end
  finish_platforms()
end

phase[90] = function()
  -- 1. defaults, trains (train 1) and platforms (platform 1)
  try("defaults train", defaults_for, "defaults-train", sched(1), function() export_trains("defaults-train", { 1 }) end)
  if platforms[1] and platforms[1].hub then
    try("defaults platform", defaults_for, "defaults-platform", platforms[1].platform.get_schedule(),
      function() export_hub("defaults-platform", 1) end)
  end

  -- 2. an emptied schedule (train 2), and one never touched (train 3)
  try("emptied", function()
    local s = sched(2)
    s.add_record({ station = "X", wait_conditions = { { type = "time", ticks = 60 } } })
    s.add_interrupt({ name = "Gone", conditions = { { type = "full" } } })
    s.remove_record({ schedule_index = 1 })
    s.remove_interrupt(1)
    read("emptied", s)
    export_trains("emptied", { 2 })
  end)
  try("untouched", function() export_trains("untouched", { 3 }) end)

  -- 3a. two trains in one group (trains 4 and 5)
  try("group", function()
    fill(sched(4), "G")
    trains[4].train.group = "Probe group"
    trains[5].train.group = "Probe group"
    read("group-4", sched(4)); read("group-5", sched(5))
    export_trains("group", { 4, 5 })
  end)
  -- a group renamed through the schedule's group
  try("group alone", function()
    trains[6].train.group = "Lonely group"
    read("group-alone", sched(6))
    export_trains("group-alone", { 6 })
  end)

  -- 3b. copy_settings between locomotives
  try("paste sources", function()
    fill(sched(7), "P")
    fill(sched(9), "Q")
    fill(sched(11), "R"); trains[11].train.group = "Paste group"; trains[12].train.group = "Paste group"
    fill(sched(14), "U")
  end)
  local function paste(case, from, to, ks)
    try(case, function()
      local r = trains[to].copy_settings(trains[from])
      note(case .. " copy_settings returned " .. json(r or {}))
      read(case .. "-target", sched(to))
      export_trains(case, ks)
    end)
  end
  paste("paste-onto-empty", 7, 8, { 7, 8 })          -- source with a schedule onto a train with none
  paste("paste-onto-scheduled", 7, 9, { 7, 9 })      -- onto a train with another schedule and an interrupt
  paste("paste-onto-group", 7, 11, { 7, 11, 12 })    -- onto a train in a group of two
  paste("paste-from-empty", 13, 14, { 13, 14 })      -- a train with no schedule onto one with

  -- 3b'. a grouped source onto a train with no group (train 11, in "Paste group" with 12, onto 15)
  try("paste grouped source", function()
    trains[15].copy_settings(trains[12])
    read("paste-grouped-source-target", sched(15))
    export_trains("paste-grouped-source", { 12, 15 })
  end)

  -- 4. wildcards (train 16)
  try("wildcards", wildcards, 16)

  -- 3c. hub onto hub (platforms 2 onto 3), and a hub with no plan onto one with (4 onto 2 after)
  if platforms[2] and platforms[2].hub and platforms[3] and platforms[3].hub then
    try("hub paste", function()
      local s = platforms[2].platform.get_schedule()
      s.add_record({ station = "vulcanus", wait_conditions = { { type = "all_requests_satisfied" } } })
      s.add_record({ station = "nauvis", wait_conditions = { { type = "time", ticks = 1200 } }, allows_unloading = false })
      s.add_interrupt({ name = "Hub-int", conditions = { { type = "any_planet_import_zero", planet = "nauvis" } },
        targets = { { station = "nauvis" } } })
      -- the planet, set three ways: change_interrupt with planet as a string, as a table, and on a record
      for i, planet in ipairs({ "vulcanus", { name = "gleba" } }) do
        try("planet " .. i, function()
          s.add_interrupt({ name = "Planet-" .. i, conditions = { { type = "full" } } })
          s.change_interrupt(s.interrupt_count, { name = "Planet-" .. i,
            conditions = { { type = "any_planet_import_zero", compare_type = "and", planet = planet } } })
        end)
      end
      try("planet on record", function()
        s.add_wait_condition({ schedule_index = 1 }, 2, "any_planet_import_zero")
        s.change_wait_condition({ schedule_index = 1 }, 2, { type = "any_planet_import_zero", compare_type = "and", planet = "fulgora" })
      end)
      read("hub-planets", s)
      local r = platforms[3].hub.copy_settings(platforms[2].hub)
      note("hub paste copy_settings returned " .. json(r or {}))
      read("hub-paste-target", platforms[3].platform.get_schedule())
      export_hub("hub-paste-source", 2)
      export_hub("hub-paste-target", 3)
    end)
  end
  flush()
end

phase[100] = function()
  flush()
  helpers.write_file(OUT .. "done.txt", "done\n", false)
  script.on_event(defines.events.on_tick, nil)
end

script.on_event(defines.events.on_tick, function(event)
  local f = phase[event.tick]
  if f then
    local ok, err = pcall(f)
    if not ok then log("ERR phase " .. event.tick .. " " .. tostring(err)); flush() end
  end
end)
