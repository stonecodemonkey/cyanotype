-- Blueprint Designer belt reader capture (development use only): the game's own screenshots of the
-- belt reader's rails, one layout each, so the designer can match which sprite each belt takes.
-- Run as a scenario (see capture.ps1). Writes script-output/bpd-belt-capture/<layout>.png, then done.txt.
-- The screenshots are game art: copy them only to C:\My\factorio\game-reference, never into the repo.

local OUT = "bpd-belt-capture/"
local E, S, W, N = defines.direction.east, defines.direction.south, defines.direction.west, defines.direction.north
local B = "transport-belt"

-- A square loop of side n, clockwise (east along the top) or anticlockwise (west along the top).
local function loop(n, clockwise)
  local t = {}
  if clockwise then
    for i = 0, n - 2 do t[#t + 1] = { B, i, 0, E } end
    for i = 0, n - 2 do t[#t + 1] = { B, n - 1, i, S } end
    for i = n - 1, 1, -1 do t[#t + 1] = { B, i, n - 1, W } end
    for i = n - 1, 1, -1 do t[#t + 1] = { B, 0, i, N } end
  else
    for i = n - 1, 1, -1 do t[#t + 1] = { B, i, 0, W } end
    for i = 0, n - 2 do t[#t + 1] = { B, 0, i, S } end
    for i = 0, n - 2 do t[#t + 1] = { B, i, n - 1, E } end
    for i = n - 1, 1, -1 do t[#t + 1] = { B, n - 1, i, N } end
  end
  return t
end

local function line(dir, n)
  local t = {}
  local dx, dy = 0, 0
  if dir == E then dx = 1 elseif dir == W then dx = -1 elseif dir == S then dy = 1 else dy = -1 end
  for i = 0, n - 1 do t[#t + 1] = { B, i * dx, i * dy, dir } end
  return t
end

-- name, belts { name, x, y, direction, extra }, the reader's index (1-based), read mode
local HOLD_ALL = defines.control_behavior.transport_belt.content_read_mode.entire_belt_hold
local HOLD = defines.control_behavior.transport_belt.content_read_mode.hold
local layouts = {
  { "line-east", line(E, 6), 3, HOLD_ALL },
  { "line-west", line(W, 6), 3, HOLD_ALL },
  { "line-south", line(S, 6), 3, HOLD_ALL },
  { "line-north", line(N, 6), 3, HOLD_ALL },
  { "loop-clockwise", loop(4, true), 2, HOLD_ALL },
  { "loop-anticlockwise", loop(4, false), 2, HOLD_ALL },
  { "turns-open", { { B, 0, 0, E }, { B, 1, 0, E }, { B, 2, 0, S }, { B, 2, 1, S }, { B, 2, 2, E }, { B, 3, 2, E },
                    { B, 4, 2, N }, { B, 4, 1, N }, { B, 4, 0, E }, { B, 5, 0, E } }, 1, HOLD_ALL },
  { "single-hold-east", { { B, 0, 0, E }, { B, 1, 0, E }, { B, 2, 0, E } }, 2, HOLD },
  { "single-hold-north", { { B, 0, 0, N }, { B, 0, -1, N }, { B, 0, -2, N } }, 2, HOLD },
  { "lone-reader-east", { { B, 0, 0, E } }, 1, HOLD_ALL },
  { "lone-reader-south", { { B, 0, 0, S } }, 1, HOLD_ALL },
  { "underground-east", { { B, 0, 0, E }, { B, 1, 0, E }, { "underground-belt", 2, 0, E, { type = "input" } },
                          { "underground-belt", 5, 0, E, { type = "output" } }, { B, 6, 0, E } }, 1, HOLD_ALL },
  { "underground-north", { { B, 0, 0, N }, { B, 0, -1, N }, { "underground-belt", 0, -2, N, { type = "input" } },
                           { "underground-belt", 0, -5, N, { type = "output" } }, { B, 0, -6, N } }, 1, HOLD_ALL },
  { "splitter-ends", { { B, 0, 0, E }, { B, 1, 0, E }, { B, 2, 0, E }, { "splitter", 3, 0.5, E }, { B, 4, 0, E }, { B, 5, 0, E } }, 2, HOLD_ALL },
  { "sideload", { { B, 0, 0, E }, { B, 1, 0, E }, { B, 2, 0, E }, { B, 3, 0, E }, { B, 4, 0, E },
                  { B, 2, -2, S }, { B, 2, -1, S } }, 1, HOLD_ALL },
  -- The wired belt's frame (connector_frame_sprites): a reader on each of the eight turns, and straight belts
  -- wired only, set to enable or disable, and both.
  { "turn-east-south", { { B, 0, 0, E }, { B, 1, 0, S }, { B, 1, 1, S } }, 2, HOLD },
  { "turn-east-north", { { B, 0, 0, E }, { B, 1, 0, N }, { B, 1, -1, N } }, 2, HOLD },
  { "turn-west-south", { { B, 1, 0, W }, { B, 0, 0, S }, { B, 0, 1, S } }, 2, HOLD },
  { "turn-west-north", { { B, 1, 0, W }, { B, 0, 0, N }, { B, 0, -1, N } }, 2, HOLD },
  { "turn-south-east", { { B, 0, 0, S }, { B, 0, 1, E }, { B, 1, 1, E } }, 2, HOLD },
  { "turn-south-west", { { B, 1, 0, S }, { B, 1, 1, W }, { B, 0, 1, W } }, 2, HOLD },
  { "turn-north-east", { { B, 0, 1, N }, { B, 0, 0, E }, { B, 1, 0, E } }, 2, HOLD },
  { "turn-north-west", { { B, 1, 1, N }, { B, 1, 0, W }, { B, 0, 0, W } }, 2, HOLD },
  { "wired-only-east", { { B, 0, 0, E }, { B, 1, 0, E }, { B, 2, 0, E } }, 2, nil },
  { "enable-east", { { B, 0, 0, E }, { B, 1, 0, E }, { B, 2, 0, E } }, 2, nil, true },
  { "enable-and-read-east", { { B, 0, 0, E }, { B, 1, 0, E }, { B, 2, 0, E } }, 2, HOLD, true },
  { "wired-only-north", { { B, 0, 0, N }, { B, 0, -1, N }, { B, 0, -2, N } }, 2, nil },
  { "fast-and-express", { { "fast-transport-belt", 0, 0, E }, { "fast-transport-belt", 1, 0, S }, { "express-transport-belt", 1, 1, S },
                          { "express-transport-belt", 1, 2, W }, { "turbo-transport-belt", 0, 2, W } }, 1, HOLD_ALL },
}

local shots = {}

local function build(s)
  s.request_to_generate_chunks({ 200, 0 }, 12)
  s.force_generate_chunk_requests()
  s.always_day = true
  local box = { { -20, -30 }, { 20 * #layouts + 60, 30 } }
  for _, e in pairs(s.find_entities(box)) do
    if e.valid and e.type ~= "character" then e.destroy() end
  end
  s.destroy_decoratives({ area = box })
  local tiles = {}
  for x = box[1][1], box[2][1] do for y = box[1][2], box[2][2] do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  s.set_tiles(tiles)

  for i, l in ipairs(layouts) do
    local name, belts, ri, mode = l[1], l[2], l[3], l[4]
    local ox = 40 + (i - 1) * 20 -- clear of the character at the origin
    local ok, err = pcall(function()
      local minx, miny, maxx, maxy = 1e9, 1e9, -1e9, -1e9
      local entities = {}
      for k, b in ipairs(belts) do
        local spec = { name = b[1], position = { ox + b[2] + 0.5, b[3] + 0.5 }, direction = b[4], force = "player" }
        for key, v in pairs(b[5] or {}) do spec[key] = v end
        local e = s.create_entity(spec)
        if not e then error("could not place " .. b[1] .. " #" .. k) end
        entities[k] = e
        minx, miny = math.min(minx, spec.position[1]), math.min(miny, spec.position[2])
        maxx, maxy = math.max(maxx, spec.position[1]), math.max(maxy, spec.position[2])
      end
      local cb = entities[ri].get_or_create_control_behavior()
      if mode then
        cb.read_contents = true
        cb.read_contents_mode = mode
      end
      if l[5] then
        cb.circuit_enable_disable = true
        cb.circuit_condition = { first_signal = { type = "virtual", name = "signal-A" }, comparator = ">", constant = 0 }
      end
      -- The game draws the rails only on a wired reader: a red wire to a combinator below the layout.
      local cc = s.create_entity({ name = "constant-combinator", position = { minx, maxy + 3 }, force = "player" })
      entities[ri].get_wire_connector(defines.wire_connector_id.circuit_red, true)
        .connect_to(cc.get_wire_connector(defines.wire_connector_id.circuit_red, true), false)
      shots[#shots + 1] = { name = name, position = { (minx + maxx) / 2, (miny + maxy + 3) / 2 },
                            w = maxx - minx + 3, h = maxy - miny + 7 }
    end)
    if not ok then helpers.write_file(OUT .. "errors.txt", name .. " " .. tostring(err) .. "\n", true) end
  end
end

script.on_event(defines.events.on_tick, function(event)
  if event.tick == 30 then
    local ok, err = pcall(build, game.surfaces.nauvis)
    if not ok then helpers.write_file(OUT .. "errors.txt", "build " .. tostring(err) .. "\n", true) end
  elseif event.tick == 90 then
    for _, shot in ipairs(shots) do
      game.take_screenshot({
        surface = game.surfaces.nauvis, position = shot.position, zoom = 2,
        resolution = { math.floor(shot.w * 64), math.floor(shot.h * 64) },
        path = OUT .. shot.name .. ".png", show_gui = false, show_entity_info = false,
        hide_clouds = true, daytime = 0, anti_alias = false,
      })
    end
  elseif event.tick == 180 then
    helpers.write_file(OUT .. "done.txt", "done\n", false)
    script.on_event(defines.events.on_tick, nil)
  end
end)
