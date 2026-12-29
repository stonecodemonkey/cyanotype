-- Cyanotype, dev only: the game check of docs/world-export.md §6. Run as a scenario through run.ps1.
-- Each case makes something in the save under a name, saves a blueprint of it while its content is B, changes the
-- save's content to A, then builds the blueprint elsewhere and reads both. All names are made up.
-- Each case is built twice: "script" (LuaItemStack.build_blueprint) and "cursor" (LuaPlayer.build_from_cursor).
-- Writes script-output/bpd-world-names-check/results.txt, one record a line:
--   READ <case> <when> <live|new> <json>     when: before, ghost (built, not revived), after
--   BP <case> <json of the blueprint as built>
--   NOTE ..., ERR <label> <error>
-- and done.txt last. Only documented API is used.

local OUT = "bpd-world-names-check/"
local lines, cases = {}, {}
local surface, scratch, player

local function log(t) lines[#lines + 1] = t end
local function json(t) return helpers.table_to_json(t) end
local function flush() helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok
end
local function create(spec)
  spec.force = "player"
  local e = surface.create_entity(spec)
  if not e then error("could not create " .. spec.name) end
  return e
end

-- ---- Content ----

local function records(tag)
  return { { station = tag .. "-load", wait_conditions = { { type = "full", compare_type = "and" } } },
           { station = tag .. "-unload", wait_conditions = { { type = "empty", compare_type = "and" } } } }
end
local function interrupt(name, tag)
  return { name = name, inside_interrupt = false,
    conditions = { { type = "time", compare_type = "and", ticks = tag == "A" and 60 or 1200 } },
    targets = { { station = tag .. "-target", wait_conditions = { { type = "inactivity", compare_type = "and", ticks = 120 } } } } }
end
local AMOUNT = { A = 111, B = 222 }
local ITEM = { A = "iron-plate", B = "copper-plate" }

local function train_content(case, loco, tag)
  local s = loco.train.get_schedule()
  s.set_records(records(tag))
  s.set_interrupts({ interrupt(case.name .. "-int", tag) })
end
local function read_train(loco)
  local s = loco.train.get_schedule()
  return { group = s.group, records = s.get_records() or {}, interrupts = s.get_interrupts() or {} }
end
local function section_of(e) return e.get_logistic_sections().get_section(1) end
local function section_content(e, tag)
  section_of(e).filters = { { value = { type = "item", name = ITEM[tag], quality = "normal", comparator = "=" }, min = AMOUNT[tag] } }
end
local function read_section(e)
  local out = {}
  for _, s in pairs(e.get_logistic_sections().sections) do out[#out + 1] = { group = s.group, filters = s.filters } end
  return out
end

-- ---- Blueprints ----

local function capture(area, strip)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = area, include_trains = true,
    include_station_names = true, include_fuel = false })
  local data = helpers.json_to_table(helpers.decode_string(string.sub(stack.export_stack(), 2)))
  if strip then strip(data.blueprint) end
  local text = json(data)
  return "0" .. helpers.encode_string(text), text
end

local function build(case, how, position)
  local stack = how == "cursor" and player.cursor_stack or scratch[1]
  stack.set_stack({ name = "blueprint" })
  local r = stack.import_stack(case.bp)
  if r ~= 0 then log("NOTE " .. case.name .. " import returned " .. r) end
  if how == "cursor" then
    player.build_from_cursor({ position = position, build_mode = defines.build_mode.forced })
    player.cursor_stack.clear()
  else
    stack.build_blueprint({ surface = surface, force = "player", position = position, build_mode = defines.build_mode.forced })
  end
end

local function box(x, y) return { { x - 11, y - 4 }, { x + 11, y + 4 } } end
local function revive(area)
  local later, n = {}, 0
  for _, g in pairs(surface.find_entities_filtered({ area = area, name = "entity-ghost" })) do
    if g.ghost_type == "locomotive" then later[#later + 1] = g elseif g.revive() then n = n + 1 end
  end
  for _, g in pairs(later) do if g.valid and g.revive() then n = n + 1 end end
  return n
end

local function strip_group(bp)
  for _, s in pairs(bp.schedules or {}) do s.schedule.records = nil; s.schedule.interrupts = nil end
end
local function strip_interrupt(bp)
  for _, s in pairs(bp.schedules or {}) do
    for _, i in pairs(s.schedule.interrupts or {}) do i.conditions = nil; i.targets = nil end
  end
end
local function strip_sections(bp)
  for _, e in pairs(bp.entities) do
    local holder = e.request_filters or (e.control_behavior and e.control_behavior.sections)
    for _, s in pairs(holder and holder.sections or {}) do s.filters = nil end
  end
end

-- kind: train | section. grouped: the train is in a group. absent: the live one is destroyed before building.
-- over: build on top of another building of the same type, which has no group.
local function add(c) cases[#cases + 1] = c end
for _, how in ipairs({ "script", "cursor" }) do
  add({ name = "group-conflict-" .. how, how = how, kind = "train", grouped = true })
  add({ name = "group-nameonly-" .. how, how = how, kind = "train", grouped = true, strip = strip_group })
  add({ name = "group-absent-" .. how, how = how, kind = "train", grouped = true, absent = true })
  add({ name = "int-conflict-" .. how, how = how, kind = "train" })
  add({ name = "int-nameonly-" .. how, how = how, kind = "train", strip = strip_interrupt })
  add({ name = "chest-conflict-" .. how, how = how, kind = "section", entity = "requester-chest" })
  add({ name = "chest-nameonly-" .. how, how = how, kind = "section", entity = "requester-chest", strip = strip_sections })
  add({ name = "chest-over-" .. how, how = how, kind = "section", entity = "requester-chest", over = true })
  add({ name = "comb-conflict-" .. how, how = how, kind = "section", entity = "constant-combinator" })
  add({ name = "robo-conflict-" .. how, how = how, kind = "section", entity = "roboport" })
end

local function read(case, when)
  local fn = case.kind == "train" and read_train or read_section
  local type_ = case.kind == "train" and "locomotive" or nil
  if case.live and case.live.valid then log("READ " .. case.name .. " " .. when .. " live " .. json(fn(case.live))) end
  local found = surface.find_entities_filtered({ area = box(40, case.y), name = type_ or case.entity })
  for _, e in pairs(found) do log("READ " .. case.name .. " " .. when .. " new " .. json(fn(e))) end
  if when == "after" and #found ~= 1 then log("ERR " .. case.name .. " new count " .. #found) end
end

local function setup(case)
  local x, y = 0, case.y
  if case.kind == "train" then
    for rx = -9, 9, 2 do create({ name = "straight-rail", position = { rx, y }, direction = 4 }) end
    case.live = create({ name = "locomotive", position = { 0, y }, orientation = 0.25 })
    if case.grouped then case.live.train.group = case.name end
    train_content(case, case.live, "B")
  else
    case.live = create({ name = case.entity, position = { 0.5, y + 0.5 } })
    local sections = case.live.get_logistic_sections()
    if sections.sections_count == 0 then sections.add_section(case.name) else sections.get_section(1).group = case.name end
    section_content(case.live, "B")
    if case.over then create({ name = case.entity, position = { 40.5, y + 0.5 } }) end
  end
  local text
  case.bp, text = capture(box(x, y), case.strip)
  log("BP " .. case.name .. " " .. text)
  if case.kind == "train" then train_content(case, case.live, "A") else section_content(case.live, "A") end
  if case.absent then case.live.destroy() end
end

-- ---- Phases ----

local phase = {}
phase[30] = function()
  player = game.players[1]
  game.forces.player.research_all_technologies()
  scratch = game.create_inventory(1)
  player.set_controller({ type = defines.controllers.god })
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 20, 120 }, 7)
  surface.force_generate_chunk_requests()
  local area = { { -20, -10 }, { 60, 260 } }
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  local tiles = {}
  for x = -20, 59 do for y = -10, 259 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
  for i, c in ipairs(cases) do c.y = 1 + 12 * (i - 1) end
end
phase[60] = function() for _, c in ipairs(cases) do try("setup " .. c.name, setup, c) end; flush() end
phase[70] = function()
  for _, c in ipairs(cases) do
    try("read " .. c.name, read, c, "before")
    if c.bp then
      local p = c.kind == "train" and { 40, c.y } or { 40.5, c.y + 0.5 }
      player.teleport(p, surface)
      try("build " .. c.name, build, c, c.how, p)
    end
  end
  flush()
end
phase[75] = function() for _, c in ipairs(cases) do try("read " .. c.name, read, c, "ghost") end end
phase[80] = function() for _, c in ipairs(cases) do try("revive " .. c.name, function() log("NOTE " .. c.name .. " revived " .. revive(box(40, c.y))) end) end end
phase[90] = function() for _, c in ipairs(cases) do try("read " .. c.name, read, c, "after") end; flush() end
phase[100] = function() helpers.write_file(OUT .. "done.txt", "done\n", false) end

script.on_event(defines.events.on_tick, function(e)
  local f = phase[e.tick]
  if f and not try("phase " .. e.tick, f) then flush() end
end)
