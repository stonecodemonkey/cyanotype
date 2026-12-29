-- Cyanotype, dev only: the done check of docs/world-export.md §7, step 5. Loaded by run.ps1 with a copy of the user's
-- save in benchmark mode, which never saves. On a surface of its own it builds bp.lua's blueprint (every name of the
-- save's export, taken as the designer takes them) for the player's force, and writes script-output/
-- bpd-world-done-check/results.json: the force's stops, trains, groups and interrupts before and after, the built
-- things read back, and the game's own export of them. compare.py judges it.

local BP = require("bp")
local OUT = "bpd-world-done-check/"
local result = { errors = {} }
local first, surface, force
local AREA = { { -10, -10 }, { 125, 90 } }

local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then result.errors[#result.errors + 1] = label .. ": " .. tostring(err) end
end

local function schedule_of(train)
  local s = train.get_schedule()
  local records = {}
  for _, r in pairs(s.get_records() or {}) do
    if not (r.temporary or r.created_by_interrupt) then records[#records + 1] = r end
  end
  return { group = s.group, records = records, interrupts = s.get_interrupts() or {} }
end

local function snapshot(where)
  local out = { stops = {}, groups = {}, interrupts = {}, logistic = {}, roboport = {} }
  for _, stop in pairs(game.train_manager.get_train_stops({ force = force })) do
    out.stops[stop.backer_name] = (out.stops[stop.backer_name] or 0) + 1
  end
  for _, train in pairs(game.train_manager.get_trains({ force = force })) do
    local s = schedule_of(train)
    local here = train.front_stock and train.front_stock.surface == surface
    if s.group and s.group ~= "" then
      local g = out.groups[s.group] or { trains = 0, here = {}, there = {} }
      out.groups[s.group] = g
      g.trains = g.trains + 1
      local list = here and g.here or g.there
      list[#list + 1] = helpers.table_to_json(s)
    end
    for _, i in pairs(s.interrupts) do
      local e = out.interrupts[i.name] or { here = {}, there = {} }
      out.interrupts[i.name] = e
      local list = here and e.here or e.there
      list[#list + 1] = helpers.table_to_json(i)
    end
  end
  for key, kind in pairs({ logistic = defines.logistic_group_type.with_trash, roboport = defines.logistic_group_type.roboport }) do
    for _, name in pairs(force.get_logistic_groups(kind)) do
      local g = force.get_logistic_group(name, kind)
      out[key][name] = { members = #g.members, filters = helpers.table_to_json(g.filters) }
    end
  end
  result[where] = out
end

local function build()
  local stack = game.create_inventory(1)[1]
  stack.set_stack({ name = "blueprint" })
  result.import = stack.import_stack(BP)
  stack.build_blueprint({ surface = surface, force = force, position = { 58, 40 }, build_mode = defines.build_mode.forced })
  local later, left = {}, 0
  for _, g in pairs(surface.find_entities_filtered({ name = "entity-ghost" })) do
    if g.ghost_type == "locomotive" then later[#later + 1] = g elseif not g.revive() then left = left + 1 end
  end
  for _, g in pairs(later) do if not g.revive() then left = left + 1 end end
  result.not_built = left
end

local function export()
  local stack = game.create_inventory(1)[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = force, area = AREA, include_trains = true, include_station_names = true, include_fuel = false })
  result.exported = stack.export_stack()
end

local steps = {
  [1] = function()
    game.autosave_enabled = false
    force = game.forces.player
    surface = game.create_surface("bpd-world-done-check", { width = 512, height = 512, default_enable_all_autoplace_controls = false })
    surface.request_to_generate_chunks({ 58, 40 }, 4)
    surface.force_generate_chunk_requests()
    for _, e in pairs(surface.find_entities()) do e.destroy() end
    local tiles = {}
    for x = AREA[1][1], AREA[2][1] - 1 do for y = AREA[1][2], AREA[2][2] - 1 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
    surface.set_tiles(tiles)
  end,
  [2] = function() snapshot("before") end,
  [3] = build,
  [5] = function() snapshot("after") end,
  [6] = export,
  [7] = function() helpers.write_file(OUT .. "results.json", helpers.table_to_json(result), false) end,
}

script.on_event(defines.events.on_tick, function(e)
  first = first or e.tick
  local step = steps[e.tick - first + 1]
  if step then try("step " .. (e.tick - first + 1), step) end
end)
