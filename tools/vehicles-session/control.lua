-- Blueprint Designer, the vehicles window session (development use only): docs/vehicles.md §8.7.
-- One question per scenario: what the game's own vehicle window writes into a blueprint. A panel says what the case
-- tests, the steps and what to watch for. Each time the vehicle's window closes, the script blueprints the vehicle
-- and records the key in question to script-output/bpd-vehicles-session/<case>.txt, and shows it in the panel.
-- case.lua, written by run.ps1, names the case. Only documented API (doc-html/runtime-api.json).

local CASE = require("case")
local OUT = "bpd-vehicles-session/"
local player, surface, vehicle
local lines = {}
local last = "— (nothing yet: close the vehicle's window to record)"

local BLUE = { 0.8, 0.9, 1 }

local function flush() helpers.write_file(OUT .. CASE .. ".txt", table.concat(lines, "\n") .. "\n", false) end
local function log(t) lines[#lines + 1] = t; flush() end

local CASES = {
  ["trunk-filter"] = {
    title = "A trunk filter set in the car's window",
    name = "car",
    key = "trunk_inventory",
    tests = "What the game writes for a trunk slot's filter set by hand: does it carry quality and comparator?",
    steps = {
      "1. Left-click the car beside you to open its window.",
      "2. Middle-click the FIRST trunk slot (top left). The filter picker opens.",
      "3. Choose Iron plate. Leave the quality as the picker shows it. Confirm.",
      "4. Close the car's window (Esc or E). The result appears below.",
    },
    expect = "Unknown. The designer writes {index, name, quality = \"normal\", comparator = \"=\"}; a script without a quality wrote {index, name}.",
  },
  ["ammo-filter"] = {
    title = "An ammo filter set in the tank's window",
    name = "tank",
    key = "ammo_inventory",
    tests = "What the game writes for an ammo slot's filter set by hand: does it carry quality and comparator?",
    steps = {
      "1. Left-click the tank beside you to open its window.",
      "2. Middle-click the FIRST ammo slot (under the cannon, the leftmost gun). The filter picker opens.",
      "3. Choose Cannon shell. Leave the quality as the picker shows it. Confirm.",
      "4. Close the tank's window (Esc or E). The result appears below.",
    },
    expect = "Unknown. The designer writes {index, name, quality = \"normal\", comparator = \"=\"}; a script without a quality wrote {index, name}.",
  },
  ["spider-request"] = {
    title = "A request set in the spidertron's window",
    name = "spidertron",
    key = "request_filters",
    tests = "What the game writes for a logistic request set by hand in a vehicle: does it carry import_from?",
    steps = {
      "1. Left-click the spidertron beside you to open its window.",
      "2. In Vehicle logistics, click the first empty request slot. Set request opens.",
      "3. Choose Iron plate, leave the amounts as they open, and click the green check.",
      "4. Close the spidertron's window (Esc or E). The result appears below.",
    },
    expect = "Unknown. The designer writes import_from = \"nauvis\", as a requester chest's request has; a script wrote none.",
  },
}

local function panel()
  local c = CASES[CASE]
  local root = player.gui.left
  if root.bpd_vehicles then root.bpd_vehicles.destroy() end
  local f = root.add({ type = "frame", name = "bpd_vehicles", direction = "vertical", caption = "Test: " .. c.title })
  f.style.maximal_width = 620
  local function line(t, bold, color)
    local l = f.add({ type = "label", caption = t })
    l.style.single_line = false
    l.style.maximal_width = 600
    if bold then l.style.font = "default-bold" end
    if color then l.style.font_color = color end
  end
  line("What it tests", true); line(c.tests)
  line("Steps", true); for _, s in ipairs(c.steps) do line(s) end
  line("Expected", true); line(c.expect)
  line("Result (recorded automatically each time the window closes)", true)
  line(c.key .. " = " .. last, false, BLUE)
  line("When done, close the game and tell Claude. Results: script-output\\bpd-vehicles-session\\" .. CASE .. ".txt")
end

-- The vehicle as a blueprint holds it: blueprinted, exported, decoded.
local function record()
  if not (vehicle and vehicle.valid) then return end
  local c = CASES[CASE]
  local inv = game.create_inventory(1)
  local s = inv[1]
  s.set_stack({ name = "blueprint" })
  local p = vehicle.position
  s.create_blueprint({ surface = surface, force = "player", area = { { p.x - 3, p.y - 3 }, { p.x + 3, p.y + 3 } } })
  local text = s.is_blueprint_setup() and s.export_stack() or nil
  inv.destroy()
  if not text then
    last = "(the blueprint was empty)"
    log("ERR empty blueprint")
    return
  end
  log("EXPORT " .. text)
  local ok, bp = pcall(function() return helpers.json_to_table(helpers.decode_string(string.sub(text, 2))) end)
  local value = "(not written)"
  if ok and bp and bp.blueprint and bp.blueprint.entities then
    for _, e in pairs(bp.blueprint.entities) do
      if e.name == c.name and e[c.key] ~= nil then value = helpers.table_to_json(e[c.key]) end
    end
  elseif not ok then
    value = "(could not decode: " .. tostring(bp) .. ")"
  end
  last = value
  log("KEY " .. c.key .. " " .. value)
end

script.on_event(defines.events.on_gui_closed, function(event)
  if event.entity and vehicle and event.entity == vehicle then
    record()
    panel()
  end
end)

local function ground()
  surface.request_to_generate_chunks({ 0, 0 }, 3)
  surface.force_generate_chunk_requests()
  local area = { { -40, -40 }, { 40, 40 } }
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = area })
  local tiles = {}
  for x = -40, 39 do for y = -40, 39 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
end

script.on_event(defines.events.on_tick, function(event)
  if event.tick ~= 30 then return end
  player = game.players[1]
  surface = game.surfaces.nauvis
  local c = CASES[CASE]
  if not c then game.print("Unknown case " .. tostring(CASE)); return end
  game.forces.player.research_all_technologies()
  surface.always_day = true
  surface.peaceful_mode = true
  game.map_settings.enemy_expansion.enabled = false
  ground()
  for _, e in pairs(surface.find_entities_filtered({ force = "enemy" })) do e.destroy() end
  vehicle = surface.create_entity({ name = c.name, position = { 4, 0 }, force = "player" })
  if not player.character then player.create_character() end
  player.teleport({ 0, 0 }, surface)
  game.forces.player.chart(surface, { { -60, -60 }, { 60, 60 } })
  log("CASE " .. CASE)
  panel()
end)
