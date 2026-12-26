-- Blueprint Designer, the small functions' game check (development use only): docs/small-functions.md §3. Run as a
-- scenario through run.ps1. Makes a space platform with the starter pack and answers two questions, unattended:
--   1. The hub's control_behavior.request_from: the hub is wired to a constant combinator, then set_requests and each
--      value of request_from are set in turn and the hub exported each time; then one export is built back over the
--      hub, to see the key read from a blueprint.
--   2. The asteroid collector's result-inventory (not optional in BlueprintEntity): a collector placed by the script
--      is exported, the key taken out of that string, the string built elsewhere and exported again.
-- Then a panel asks the user for one screenshot (a script can't open a circuit panel) and to close the game.
-- Writes under script-output/bpd-small-functions-check/:
--   results.txt  one record a line, by its first word:
--                HUB <case> read <value>     what the API reads back after setting
--                BP <case> <json>            the game's export, decoded
--                IMPORT <case> <code>        import_stack's result (0 is fine)
--                BUILT <case> <n> ghosts, <m> revived
--                NOTE ..., ERR <label> <error>
--   done.txt     written when the unattended part is over
-- Only documented API (doc-html/runtime-api.json) is used.

local OUT = "bpd-small-functions-check/"
local lines = {}
local scratch, platform, hub, surface

local function log(text) lines[#lines + 1] = text end
local function flush() helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

local function decode(text) return helpers.json_to_table(helpers.decode_string(string.sub(text, 2))) end
local function encode(t) return "0" .. helpers.encode_string(helpers.table_to_json(t)) end

local function export(case, area)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = area, always_include_tiles = false })
  local text = stack.export_stack()
  log("BP " .. case .. " " .. helpers.table_to_json(decode(text)))
  return text
end

local function build(case, text, position)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  log("IMPORT " .. case .. " " .. stack.import_stack(text))
  local ghosts = stack.build_blueprint({ surface = surface, force = "player", position = position,
    build_mode = defines.build_mode.forced })
  local revived = 0
  for _, g in pairs(ghosts) do
    if g.valid and g.name == "entity-ghost" and g.revive() then revived = revived + 1 end
  end
  log("BUILT " .. case .. " " .. #ghosts .. " ghosts, " .. revived .. " revived")
end

-- ---- 1. The hub ----

local function hub_area()
  local p = hub.position
  return { { p.x - 5, p.y - 5 }, { p.x + 5, p.y + 5 } }
end

local function hub_cases()
  local p = hub.position
  local cc = surface.create_entity({ name = "constant-combinator", position = { p.x + 4.5, p.y - 3.5 }, force = "player" })
  local red = defines.wire_connector_id.circuit_red
  if not cc.get_wire_connector(red, true).connect_to(hub.get_wire_connector(red, true)) then log("NOTE wire not connected") end
  local cb = hub.get_or_create_control_behavior()
  log("HUB default read set_requests=" .. tostring(cb.set_requests) .. " request_from=" .. tostring(cb.request_from))
  export("hub-default", hub_area())
  cb.set_requests = true
  log("HUB set_requests read " .. tostring(cb.set_requests) .. " request_from=" .. tostring(cb.request_from))
  export("hub-set_requests", hub_area())
  local keep
  for _, value in ipairs({ "planet", "platforms", "all" }) do
    cb.request_from = value
    log("HUB " .. value .. " read " .. tostring(cb.request_from))
    local text = export("hub-" .. value, hub_area())
    if value == "platforms" then keep = text end
  end
  cb.set_requests = false
  cb.request_from = "planet"
  log("HUB unticked-planet read set_requests=" .. tostring(cb.set_requests) .. " request_from=" .. tostring(cb.request_from))
  export("hub-unticked-planet", hub_area())
  try("bad value", function() cb.request_from = "nowhere" end)
  log("HUB after-bad read " .. tostring(cb.request_from))
  -- Build the "platforms" export back over the hub, set to planet and unticked now.
  build("hub-paste", keep, hub.position)
  cb = hub.get_control_behavior()
  log("HUB pasted read set_requests=" .. tostring(cb.set_requests) .. " request_from=" .. tostring(cb.request_from))
  cb.set_requests = false
  cb.request_from = "all"
end

-- ---- 2. The collector ----

local function collector_cases()
  local p = hub.position
  local y0 = math.floor(p.y) + 8
  local tiles = {}
  for x = math.floor(p.x) - 12, math.floor(p.x) + 12 do
    for y = y0, y0 + 10 do tiles[#tiles + 1] = { name = "space-platform-foundation", position = { x, y } } end
  end
  surface.set_tiles(tiles)
  local a = { p.x - 6.5, y0 + 4.5 }
  local placed = surface.create_entity({ name = "asteroid-collector", position = a, force = "player",
    direction = defines.direction.south })
  log("NOTE placed " .. tostring(placed and placed.valid))
  local text = export("collector-placed", { { a[1] - 2, a[2] - 2 }, { a[1] + 2, a[2] + 2 } })
  local t = decode(text)
  local had = 0
  for _, e in pairs(t.blueprint.entities or {}) do
    if e["result-inventory"] ~= nil then had = had + 1 end
    e["result-inventory"] = nil
  end
  log("NOTE removed result-inventory from " .. had .. " entities")
  log("BP collector-stripped " .. helpers.table_to_json(t))
  local b = { p.x + 6.5, y0 + 4.5 }
  build("collector-stripped", encode(t), b)
  export("collector-rebuilt", { { b[1] - 2, b[2] - 2 }, { b[1] + 2, b[2] + 2 } })
end

-- ---- The panel ----

local STEPS = {
  "[font=default-bold]Small functions check[/font]: one screenshot of the hub's circuit panel.",
  "1. Click Go to the platform below.",
  "2. Open the hub (left click). In its window, open the circuit network panel.",
  "3. Tick Set requests. If anything appears for where requests come from, open it too.",
  "4. Take a screenshot of the window (Win+Shift+S) and save it as",
  "    C:\\My\\factorio\\screenshots\\hub-set-requests.png",
  "5. Close the game (no need to save).",
}

local function show_panel(player)
  if player.gui.left.bpd_check then player.gui.left.bpd_check.destroy() end
  local frame = player.gui.left.add({ type = "frame", name = "bpd_check", direction = "vertical", caption = "Blueprint Designer check" })
  for _, text in ipairs(STEPS) do frame.add({ type = "label", caption = text }) end
  frame.add({ type = "button", name = "bpd_go_hub", caption = "Go to the platform" })
end

script.on_event(defines.events.on_gui_click, function(e)
  local player = game.get_player(e.player_index)
  if e.element.name == "bpd_go_hub" and hub and hub.valid then player.teleport({ hub.position.x, hub.position.y + 6 }, hub.surface) end
end)

-- ---- Phases ----

local phase = {}

phase[30] = function()
  game.forces.player.research_all_technologies()
  scratch = game.create_inventory(1)
  try("god", function() game.players[1].set_controller({ type = defines.controllers.god }) end)
  try("platform", function()
    platform = game.forces.player.create_space_platform({ name = "Small functions check", planet = "nauvis",
      starter_pack = "space-platform-starter-pack" })
  end)
  flush()
end

phase[60] = function()
  try("starter pack", function() hub = platform.apply_starter_pack() or platform.hub end)
  if not hub then log("ERR hub none") flush() return end
  surface = hub.surface
  try("hub", hub_cases)
  try("collector", collector_cases)
  flush()
  helpers.write_file(OUT .. "done.txt", "done\n", false)
  show_panel(game.players[1])
end

script.on_event(defines.events.on_tick, function(e)
  local f = phase[e.tick]
  if f then try("phase " .. e.tick, f) end
end)
