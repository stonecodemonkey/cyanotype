-- Cyanotype, dev only: artillery's range as the game's map view shows it (docs/turret-range.md section 4), with the fog
-- lifted and the view wide enough for the whole circle; and two cases control.lua left out. run.ps1 -Map runs it.
local OUT = "bpd-turret-range/"
local HALF = 352
local lines = {}
local player, surface, force
local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function make(name, x, y, quality)
  local e = surface.create_entity({ name = name, position = { x, y }, quality = quality, force = "player", raise_built = false })
  if not e then log("ERR no " .. name) end
  return e
end
local function artillery() return make("artillery-turret", 0.5, 0.5) end
local function some()
  make("gun-turret", -60, 0); make("rocket-turret", 0.5, 0.5); make("flamethrower-turret", 60.5, 0); make("artillery-turret", 0.5, 60.5)
end
local WIDE = 0.05 -- 1.6 pixels a tile: 675 tiles from top to bottom on a 1080 window
local CASES = {
  { name = "map-artillery-hover", lay = artillery, hover = true },
  { name = "map-artillery-coverage", lay = artillery, coverage = true },
  { name = "map-artillery-coverage-hover", lay = artillery, coverage = true, hover = true },
  { name = "map-artillery-coverage-research-1", lay = artillery, coverage = true, range = 0.3 },
  { name = "map-artillery-coverage-hover-research-1", lay = artillery, coverage = true, hover = true, range = 0.3 },
  { name = "map-artillery-coverage-legendary", lay = function() return make("artillery-turret", 0.5, 0.5, "legendary") end, coverage = true },
  { name = "map-artillery-wagon-coverage", lay = function()
      for y = -9, 9, 2 do make("straight-rail", 1, y) end
      return make("artillery-wagon", 1, 0)
    end, coverage = true, hover = true },
  { name = "map-artillery-in-hand", lay = artillery, hand = "artillery-turret" },
  { name = "map-artillery-remote-in-hand", lay = artillery, hand = "artillery-targeting-remote" },
  { name = "world-artillery-hover-wide", lay = artillery, hover = true, world = true },
  { name = "world-artillery-remote-wide", lay = artillery, hand = "artillery-targeting-remote", world = true },
  { name = "map-others-coverage", lay = some, coverage = true, zoom = 0.15 },
  { name = "map-others-hover-rocket", lay = function() some(); return surface.find_entity("rocket-turret", { 0.5, 0.5 }) end, hover = true, zoom = 0.15 },
  { name = "world-rocket-legendary", lay = function()
      for _, d in ipairs({ 15, 22, 54 }) do make("stone-wall", d + 0.5, 0.5); make("stone-wall", 0.5, d + 0.5) end
      return make("rocket-turret", 0.5, 0.5, "legendary")
    end, hover = true, world = true, zoom = 0.28 },
  { name = "world-hand-gun-field", lay = function()
      for x = -144, 144, 24 do for y = -96, 96, 24 do make("gun-turret", x, y) end end
    end, hand = "gun-turret", world = true, zoom = 0.45 },
  -- Quality and research together. West of the middle, so the east edge stays on the map: 1.6 pixels a tile, the view's
  -- middle at 0.5; the edge at -175.5 + the range.
  { name = "combined-normal-research-1", lay = function() return make("artillery-turret", -175.5, 0.5) end, coverage = true, range = 0.3 },
  { name = "combined-legendary", lay = function() return make("artillery-turret", -175.5, 0.5, "legendary") end, coverage = true },
  { name = "combined-legendary-research-1", lay = function() return make("artillery-turret", -175.5, 0.5, "legendary") end, coverage = true, range = 0.3 },
}
local ONLY = "" -- run.ps1 -Only: the start of the names of the cases to run
for i = #CASES, 1, -1 do if CASES[i].name:sub(1, #ONLY) ~= ONLY then table.remove(CASES, i) end end

local function setup()
  player, surface, force = game.players[1], game.surfaces.nauvis, game.forces.player
  surface.request_to_generate_chunks({ 0, 0 }, HALF / 32)
  surface.force_generate_chunk_requests()
  surface.always_day, surface.peaceful_mode = true, true
  local tiles = {}
  for x = -HALF, HALF - 1 do for y = -HALF, HALF - 1 do tiles[#tiles + 1] = { name = "refined-concrete", position = { x, y } } end end
  surface.set_tiles(tiles)
  surface.create_global_electric_network()
  player.set_controller({ type = defines.controllers.remote, position = { 0.5, 0.5 }, surface = surface })
  player.game_view_settings.update_entity_selection = false
end

local function lay(case)
  player.clear_cursor()
  player.selected = nil
  for _, e in pairs(surface.find_entities_filtered({ area = { { -HALF, -HALF }, { HALF, HALF } } })) do
    if e.valid and e.type ~= "character" then e.destroy() end
  end
  force.artillery_range_modifier = case.range or 0
  -- The map from the start, or the world however far out.
  player.zoom_limits = { closest = { zoom = 4 }, furthest = { zoom = 0.02 }, furthest_game_view = { zoom = case.world and 0.02 or 5 } }
  player.zoom = case.zoom or WIDE
  player.map_view_settings = { ["show-turret-range"] = case.coverage or false }
  local target = case.lay()
  if case.hand then player.cursor_stack.set_stack({ name = case.hand, count = 1 }) end
  return target
end

local STEP = 130
local target
script.on_event(defines.events.on_tick, function(e)
  local ok, err = pcall(function()
    if e.tick == 30 then setup() end
    local t = e.tick - 90
    if t < 0 then return end
    -- Charting a chunk shows it for a while: over and over, no fog.
    if t % 60 == 0 then force.chart(surface, { { -HALF, -HALF }, { HALF - 1, HALF - 1 } }) end
    local i, phase = math.floor(t / STEP) + 1, t % STEP
    local case = CASES[i]
    if not case then
      if t == #CASES * STEP then helpers.write_file(OUT .. "done.txt", "done", false) end
      return
    end
    if phase == 0 then target = lay(case) end
    if case.hover and target and target.valid then player.selected = target end
    if phase == 90 then
      local s = player.selected
      log("SHOT " .. case.name .. " selected=" .. (s and s.name or "none") .. " zoom=" .. player.zoom .. " mode=" .. player.render_mode
        .. " fogfree=" .. tostring(force.is_chunk_visible(surface, { 0, 0 }) and force.is_chunk_visible(surface, { 9, 9 })) .. " hand=" .. (player.cursor_stack.valid_for_read and player.cursor_stack.name or "none"))
      helpers.write_file(OUT .. "shoot-" .. i .. ".txt", case.name, false)
    end
  end)
  if not ok then log("ERR " .. e.tick .. " " .. tostring(err)) end
end)
