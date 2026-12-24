-- Blueprint Designer, M5 drag session (development use only): docs/m5-plan.md §4 A4. Run as a scenario (see run.ps1).
-- Sets up a sandbox for the user to lay the planner's drag cases by hand: everything researched, a character in power
-- armour, infinity chests of rail stock at the spawn, and the ten cases in a row on lab tiles, each with its start piece
-- placed, a refined concrete marker where the cursor ends, and a label saying what to do. Nothing is recorded by script:
-- the user saves the result as a blueprint in the game's library, and the designer imports it.

local SPACING = 64 -- tiles between cases, along x
local ROW_Y = 0

-- Each case: the start piece (straight-rail in a direction), the end the drag starts from (its 16-way direction),
-- the cursor's offset from the start piece's centre (x east, y south), and what the track should do.
local CASES = {
  { dir = 4, from = 4, dx = 14, dy = -14, expect = "90° turn left (north)" },
  { dir = 4, from = 4, dx = 14, dy = 14, expect = "90° turn right (south)" },
  { dir = 4, from = 4, dx = 20, dy = -20, expect = "a wider 90° turn left" },
  { dir = 4, from = 4, dx = 16, dy = -8, expect = "45° turn left (ends diagonal)" },
  { dir = 4, from = 4, dx = 26, dy = -10, expect = "S-bend, 10 tiles across, ends heading east" },
  { dir = 4, from = 4, dx = 22, dy = -6, expect = "lane change, 6 tiles across, ends heading east" },
  { dir = 4, from = 4, dx = 20, dy = 0, expect = "straight on" },
  { dir = 4, from = 4, dx = -10, dy = -6, expect = "back behind the start (whatever the game does)" },
  { dir = 2, from = 2, dx = 8, dy = -20, expect = "from the diagonal, a turn to north" },
  { dir = 2, from = 2, dx = 16, dy = -16, expect = "diagonal on" },
}

local STOCK = {
  "rail", "rail-ramp", "rail-support", "rail-signal", "rail-chain-signal", "train-stop",
  "locomotive", "cargo-wagon", "fluid-wagon", "artillery-wagon", "refined-concrete", "small-lamp",
}

local DIRECTION_NAMES = { [0] = "north", [2] = "north-east", [4] = "east", [6] = "south-east", [8] = "south",
  [10] = "south-west", [12] = "west", [14] = "north-west" }

local function setup(player)
  local force = game.forces.player
  force.research_all_technologies()
  local s = game.surfaces.nauvis
  s.always_day = true
  s.peaceful_mode = true
  game.map_settings.enemy_expansion.enabled = false
  game.map_settings.pollution.enabled = false

  local left, right = -40, (#CASES - 1) * SPACING + 60
  local top, bottom = -50, 50
  s.request_to_generate_chunks({ (left + right) / 2, 0 }, math.ceil((right - left) / 64) + 1)
  s.force_generate_chunk_requests()
  local area = { { left, top }, { right, bottom } }
  for _, e in pairs(s.find_entities(area)) do
    if e.valid and e.type ~= "character" then e.destroy() end
  end
  s.destroy_decoratives({ area = area })
  local tiles = {}
  for x = left, right - 1 do
    for y = top, bottom - 1 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end
  end
  s.set_tiles(tiles)

  -- The character, in power armour, with rails in hand's reach.
  if not player.character then
    player.create_character()
  end
  player.teleport({ -20, 0 }, s)
  local armor = player.get_inventory(defines.inventory.character_armor)
  armor.clear()
  armor.insert({ name = "power-armor-mk2" })
  local grid = armor[1].grid
  if grid then
    for _, name in ipairs({ "fusion-reactor-equipment", "fusion-reactor-equipment", "exoskeleton-equipment",
      "exoskeleton-equipment", "exoskeleton-equipment", "exoskeleton-equipment", "personal-roboport-mk2-equipment",
      "battery-mk2-equipment", "battery-mk2-equipment" }) do
      pcall(function() grid.put({ name = name }) end)
    end
  end
  local main = player.get_main_inventory()
  if main then
    main.insert({ name = "rail", count = 1000 })
    main.insert({ name = "rail-signal", count = 50 })
    main.insert({ name = "rail-chain-signal", count = 50 })
    main.insert({ name = "construction-robot", count = 50 })
  end

  -- Infinity chests of rail stock by the spawn, always full.
  for k, name in ipairs(STOCK) do
    local chest = s.create_entity({ name = "infinity-chest", position = { -30 + (k - 1) % 6 * 2, -6 + math.floor((k - 1) / 6) * 2 },
      force = "player" })
    if chest then
      chest.set_infinity_container_filter(1, { name = name, count = prototypes.item[name].stack_size, mode = "exactly" })
    end
  end
  rendering.draw_text({ text = "Rail stock (always full)", surface = s, target = { -25, -9 }, color = { 1, 1, 1 },
    scale = 1.5, alignment = "center" })

  -- The cases.
  for i, c in ipairs(CASES) do
    local bx = (i - 1) * SPACING
    -- On the rail grid: straight east-west at odd x and y; straight diagonal at even x and y.
    local px, py = (c.dir == 4) and bx + 1 or bx, (c.dir == 4) and ROW_Y + 1 or ROW_Y
    local start = s.create_entity({ name = "straight-rail", position = { px, py }, direction = c.dir, force = "player" })
    local tx, ty = px + c.dx, py + c.dy
    -- The marker: 2 by 2 refined concrete centred on the cursor's spot (rails build over tiles).
    local marker = {}
    for x = math.floor(tx - 1), math.floor(tx) do
      for y = math.floor(ty - 1), math.floor(ty) do marker[#marker + 1] = { name = "refined-concrete", position = { x, y } } end
    end
    s.set_tiles(marker)
    rendering.draw_circle({ color = { 1, 0.8, 0.1 }, radius = 0.6, width = 3, filled = false, target = { tx, ty }, surface = s })
    local label = string.format("Case %d: click the arrow on the %s end of this piece, then click the marker.", i,
      DIRECTION_NAMES[c.from] or tostring(c.from))
    rendering.draw_text({ text = label, surface = s, target = { px, py + 4 }, color = { 1, 1, 1 }, scale = 1.2, alignment = "center" })
    rendering.draw_text({ text = "Expected: " .. c.expect, surface = s, target = { px, py + 5.5 }, color = { 0.8, 0.9, 1 },
      scale = 1.1, alignment = "center" })
    rendering.draw_text({ text = "Case " .. i .. " marker", surface = s, target = { tx, ty - 2 }, color = { 1, 0.8, 0.1 },
      scale = 1, alignment = "center" })
    if not start then game.print("Case " .. i .. ": the start piece could not be placed.") end
  end
  game.print("Drag session ready: the ten cases run east from here, " .. SPACING .. " tiles apart. Rail stock is in the chests by the spawn.")
end

script.on_event(defines.events.on_tick, function(event)
  if event.tick ~= 30 then return end
  local player = game.players[1]
  if player then setup(player) end
end)
