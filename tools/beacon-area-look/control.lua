-- Cyanotype, dev only: what the game draws for a beacon's area (docs/beacon-area.md §4). Unattended: each case wipes the
-- map, lays its buildings out, and puts a building under the cursor by script, or an item in the hand, which the game
-- draws where the mouse is. Then a shoot-*.txt has run.ps1 picture the game's window: the game's own screenshots leave
-- out the cursor's boxes and tooltip. Only documented API (doc-html/runtime-api.json) is used.
local OUT = "bpd-beacon-area/"
local lines = {}
local player, surface
local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end

local function make(name, x, y, modules)
  local e = surface.create_entity({ name = name, position = { x, y }, force = "player", raise_built = false })
  if not e then log("ERR no " .. name .. " at " .. x .. "," .. y); return nil end
  if modules then e.get_module_inventory().insert({ name = "speed-module", count = modules }) end
  if name == "assembling-machine-2" or name == "assembling-machine-1" then e.set_recipe("iron-gear-wheel") end
  return e
end

-- Round a beacon at (0.5, 0.5), whose tiles in reach are -4 to 5 each way: inside, half in, and touching but outside.
local function round_beacon(modules)
  local b = make("beacon", 0.5, 0.5, modules)
  make("assembling-machine-2", 5.5, 0.5)    -- its first column in reach
  make("assembling-machine-2", -5.5, 0.5)   -- touching the area from outside
  make("assembling-machine-1", 0.5, -3.5)   -- in reach, takes no beacon effects
  make("lab", 0.5, 4.5)
  make("electric-furnace", -3.5, -3.5)
  make("stone-furnace", -3, 4)              -- in reach, takes no beacon effects
  make("inserter", 3.5, -2.5)
  make("beacon", 4.5, 4.5, 2)
  return b
end

-- Beacons and machines over and over, so that the hand is near some wherever the mouse is.
local function field()
  for x = -36, 36, 12 do
    for y = -36, 36, 12 do
      make("beacon", x + 0.5, y + 0.5, (x + y) % 24 == 0 and 2 or nil)
      make("assembling-machine-2", x + 5.5, y + 0.5)
      make("assembling-machine-1", x + 0.5, y + 5.5)
      make("lab", x + 5.5, y + 5.5)
    end
  end
end

local CASES = {
  { name = "1-beacon-with-modules", lay = function() return round_beacon(2) end },
  { name = "2-empty-beacon", lay = function() return round_beacon(nil) end },
  { name = "3-machine-two-beacons", lay = function()
      make("beacon", -3.5, 0.5, 2) -- west: modules; east: empty; the third is out of reach
      make("beacon", 4.5, 0.5)
      make("beacon", 0.5, 8.5, 2)
      return make("assembling-machine-2", 0.5, 0.5)
    end },
  { name = "4-hand-beacon", hand = "beacon", lay = field },
  { name = "5-hand-assembling-machine-2", hand = "assembling-machine-2", lay = field },
}
for _, hand in ipairs({ "assembling-machine-1", "stone-furnace", "lab", "electric-mining-drill", "pumpjack", "inserter",
  "medium-electric-pole", "speed-module" }) do
  CASES[#CASES + 1] = { name = "6-hand-" .. hand, hand = hand, lay = field }
end

local function world()
  player, surface = game.players[1], game.surfaces.nauvis
  surface.request_to_generate_chunks({ 0, 0 }, 3)
  surface.force_generate_chunk_requests()
  surface.always_day, surface.peaceful_mode = true, true
  local area = { { -64, -64 }, { 64, 64 } }
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = area })
  local tiles = {}
  for x = -64, 63 do for y = -64, 63 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
  game.forces.player.research_all_technologies()
  surface.create_global_electric_network()
  if not player.character then player.create_character() end
  player.teleport({ 0.5, 11.5 }, surface)
  player.character_build_distance_bonus, player.character_reach_distance_bonus = 100, 100
  player.game_view_settings.update_entity_selection = false
end

local function lay(case)
  player.clear_cursor()
  player.get_main_inventory().clear()
  player.selected = nil
  for _, e in pairs(surface.find_entities_filtered({ area = { { -64, -64 }, { 64, 64 } } })) do
    if e.valid and e.type ~= "character" then e.destroy() end
  end
  local source = surface.create_entity({ name = "electric-energy-interface", position = { 60, 60 }, force = "player" })
  source.electric_buffer_size, source.power_production, source.energy = 1e9, 1e8, 1e9
  local target = case.lay()
  if case.hand then player.cursor_stack.set_stack({ name = case.hand, count = 10 }) end
  player.game_view_settings.show_entity_info = false
  return target
end

local STEP = 100 -- ticks a case
local target
script.on_event(defines.events.on_tick, function(e)
  local ok, err = pcall(function()
    if e.tick == 30 then world() end
    local t = e.tick - 60
    if t < 0 then return end
    local i, phase = math.floor(t / STEP) + 1, t % STEP
    local case = CASES[i]
    if not case then
      if t == #CASES * STEP then helpers.write_file(OUT .. "done.txt", "done", false) end
      return
    end
    if phase == 0 then target = lay(case) end
    if target and target.valid then player.selected = target end
    if phase == 45 then
      local s = player.selected
      log("SHOT " .. case.name .. " selected=" .. (s and s.name or "none") .. " hand=" .. (player.cursor_stack.valid_for_read and player.cursor_stack.name or "none"))
      helpers.write_file(OUT .. "shoot-" .. i .. ".txt", case.name, false)
    end
  end)
  if not ok then log("ERR " .. e.tick .. " " .. tostring(err)) end
end)
