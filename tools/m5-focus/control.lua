-- Blueprint Designer, focused game checks (development use only). Run as a scenario (see run.ps1 -Case NAME).
-- One question per scenario: a panel says what it tests, the steps and what to expect, and the script records each
-- placement itself (on_built_entity) to script-output/bpd-m5-focus/<case>.txt and shows it live in the panel.
-- case.lua, written by run.ps1, names the case.

local CASE = require("case")
local OUT = "bpd-m5-focus/"
local player, surface
local rings = {}   -- { name, x, y, zone = {x0, y0, x1, y1}, target = {x, y}, result }
local lines = {}

local GOLD, BLUE = { 1, 0.8, 0.1 }, { 0.8, 0.9, 1 }

local function json(t) return helpers.table_to_json(t) end
local function flush() helpers.write_file(OUT .. CASE .. ".txt", table.concat(lines, "\n") .. "\n", false) end
local function log(t) lines[#lines + 1] = t; flush() end

local function create(spec)
  spec.force = spec.force or "player"
  local e = surface.create_entity(spec)
  if not e then error("could not create " .. spec.name) end
  return e
end
local function track(x0, x1, y) for x = x0, x1, 2 do create({ name = "straight-rail", position = { x, y }, direction = 4 }) end end

local function ring(name, x, y, zone, target, extra)
  rendering.draw_circle({ color = GOLD, radius = 0.35, width = 3, filled = false, target = { x, y }, surface = surface })
  rendering.draw_text({ text = name, surface = surface, target = { x, y + 0.5 }, color = GOLD, scale = 1, alignment = "center" })
  local r = { name = name, x = x, y = y, zone = zone, target = target, result = "—" }
  if extra then for k, v in pairs(extra) do r[k] = v end end
  rings[#rings + 1] = r
  return r
end
local function in_zone(r, p) return p.x >= r.zone[1] and p.x <= r.zone[3] and p.y >= r.zone[2] and p.y <= r.zone[4] end
local function fmt(v) return string.format("%.2f", v) end
local function at(p) return "(" .. fmt(p.x) .. ", " .. fmt(p.y) .. ")" end
local function same(p, q) return math.abs(p.x - q[1]) < 0.02 and math.abs(p.y - q[2]) < 0.02 end

-- ---- The cases ----

local DISTANCES = { 0.5, 1, 1.5, 2, 2.5, 3, 3.5, 4, 5 }

local CASES = {}

CASES["signal-reach"] = {
  title = "Signal snap reach",
  tests = "How far from a signal spot the cursor can be and still have the signal snap to it.",
  steps = {
    "1. Take a rail signal (the stock chest by the spawn, or your inventory).",
    "2. Put the cursor on each gold ring north of the track, and left-click once. Rings are 0.5 to 5 tiles north of the spot line.",
    "3. Where the hand turns red, the game refuses: just move on.",
  },
  expect = "Close rings: the signal lands on the spot just south of the ring (on the track's edge). Far rings: refused.",
  setup = function()
    track(1, 61, 1)
    for i, d in ipairs(DISTANCES) do
      local x = 4.5 + (i - 1) * 6
      ring(tostring(d), x, -0.5 - d, { x - 3, -12, x + 3, 12 }, { x, -0.5 }, { d = d })
    end
  end,
  built = function(e, r)
    return (same(e.position, r.target) and "on its spot " or "at ") .. at(e.position) .. ", direction " .. e.direction
  end,
  types = { ["rail-signal"] = true, ["rail-chain-signal"] = true },
}

CASES["stop-reach"] = {
  title = "Train stop snap reach",
  tests = "How far from a stop spot the cursor can be and still have the stop snap to it.",
  steps = {
    "1. Take a train stop.",
    "2. Put the cursor on each gold ring south of the track, and left-click once. Rings are 0.5 to 5 tiles south of the stop spot.",
    "3. Where the hand turns red, the game refuses: just move on.",
  },
  expect = "Close rings: the stop lands on the spot 2 tiles south of the track, facing east. Far rings: refused.",
  setup = function()
    track(1, 81, 1)
    for i, d in ipairs(DISTANCES) do
      local x = 5 + (i - 1) * 8
      ring(tostring(d), x, 3 + d, { x - 4, -12, x + 4, 14 }, { x, 3 }, { d = d })
    end
  end,
  built = function(e, r)
    return (same(e.position, r.target) and "on its spot " or "at ") .. at(e.position) .. ", direction " .. e.direction
  end,
  types = { ["train-stop"] = true },
}

CASES["stop-r"] = {
  title = "R with a train stop in hand",
  tests = "What R does to a train stop in hand beside track: turn it, move it across the track, or nothing.",
  steps = {
    "1. Take a train stop. Hover ring A (south of the track). Note the ghost: its yellow arrows show its direction.",
    "2. Press R once and watch the ghost. Left-click.",
    "3. Hover ring B (north of the track) and left-click without pressing R.",
    "4. Tell Claude what R did to the ghost.",
  },
  expect = "Unknown: the panel records where each stop landed and which way it faces.",
  setup = function()
    track(1, 41, 1)
    ring("A", 11, 3, { 1, -12, 20, 12 }, { 11, 3 })
    ring("B", 31, -1, { 21, -12, 41, 12 }, { 31, -1 })
  end,
  built = function(e)
    local names = { [0] = "north", [4] = "east", [8] = "south", [12] = "west" }
    return "at " .. at(e.position) .. ", facing " .. (names[e.direction] or tostring(e.direction))
  end,
  types = { ["train-stop"] = true },
}

-- A locomotive's snap spot for an east-facing stop at (sx, y + 2): its centre 3 tiles back, on the track.
CASES["loco-snap"] = {
  title = "Locomotive snap to a stop: how far",
  tests = "From how far behind a stop a locomotive in hand snaps to stand at it.",
  steps = {
    "1. Take a locomotive. Press R until its ghost faces EAST (front to the right).",
    "2. On each track, put the cursor on the gold ring and left-click once. Each stop is east of its ring;",
    "   the rings are 0.5 to 5 tiles behind (west of) the spot where a locomotive stands at the stop.",
  },
  expect = "Close rings: the locomotive jumps to stand at the stop (its front level with the stop). Far rings: it stays where clicked.",
  setup = function()
    for i, d in ipairs(DISTANCES) do
      local y = 1 + (i - 1) * 8
      track(1, 41, y)
      local st = create({ name = "train-stop", position = { 31, y + 2 }, direction = 4 })
      st.backer_name = "Snap " .. d
      ring(tostring(d), 28 - d, y, { 0, y - 3, 42, y + 3 }, { 28, y }, { d = d })
    end
  end,
  built = function(e, r)
    local face = math.abs(e.orientation - 0.25) < 0.01 and "east" or (math.abs(e.orientation - 0.75) < 0.01 and "west" or fmt(e.orientation))
    local snapped = same(e.position, r.target) and "SNAPPED to the stop" or ("stayed: " .. fmt(28 - e.position.x) .. " behind the stop's spot")
    return snapped .. ", at " .. at(e.position) .. ", facing " .. face
  end,
  types = { ["locomotive"] = true },
}

CASES["loco-join-or-stop"] = {
  title = "Locomotive: join a wagon, or snap to a stop?",
  tests = "Which wins when a locomotive in hand could both join the wagon behind it and snap to the stop ahead.",
  steps = {
    "1. Take a locomotive. Press R until its ghost faces EAST.",
    "2. On each track, put the cursor on the gold ring and left-click once.",
    "   a: the ring is between the join spot and the stop spot.  b: on the join spot.  c: on the stop spot.",
  },
  expect = "Unknown: the panel says whether it joined the wagon, snapped to the stop, or neither.",
  setup = function()
    for i, c in ipairs({ { "a", -0.4 }, { "b", -0.8 }, { "c", 0 } }) do
      local y = 1 + (i - 1) * 8
      track(1, 41, y)
      local st = create({ name = "train-stop", position = { 31, y + 2 }, direction = 4 })
      st.backer_name = "Join " .. c[1]
      create({ name = "cargo-wagon", position = { 28 - 7.8, y }, orientation = 0.25 })
      ring(c[1], 28 + c[2], y, { 21, y - 3, 42, y + 3 }, { 28, y }, { join = { 28 - 0.8, y } })
    end
  end,
  built = function(e, r)
    local joined = e.train and #e.train.carriages > 1
    local where = same(e.position, r.target) and "at the STOP's spot" or (same(e.position, r.join) and "at the JOIN spot" or ("at " .. at(e.position)))
    return where .. (joined and ", JOINED the wagon" or ", not joined") .. ", at " .. at(e.position)
  end,
  types = { ["locomotive"] = true },
}

CASES["loco-stop-colour"] = {
  title = "Locomotive placed at a coloured stop: its colour",
  tests = "Whether placing a locomotive at a coloured stop gives it the stop's colour.",
  steps = {
    "1. Take a locomotive. Press R until its ghost faces EAST.",
    "2. Left-click on ring A (it should snap to the blue stop).",
    "3. Left-click on ring B (no stop on that track).",
  },
  expect = "Unknown: the panel shows each locomotive's colour and its copy-colour setting.",
  setup = function()
    track(1, 41, 1)
    local st = create({ name = "train-stop", position = { 31, 3 }, direction = 4 })
    st.backer_name = "Blue stop"
    st.color = { r = 0.1, g = 0.3, b = 1 }
    ring("A", 27, 1, { 0, -3, 42, 3 }, { 28, 1 })
    track(1, 41, 9)
    ring("B", 27, 9, { 0, 6, 42, 12 }, { 28, 9 })
  end,
  built = function(e)
    local c = e.color
    local cs = c and ("r " .. fmt(c.r) .. " g " .. fmt(c.g) .. " b " .. fmt(c.b)) or "none (the default)"
    return "at " .. at(e.position) .. ", colour " .. cs .. ", copy colour from stop " .. tostring(e.copy_color_from_train_stop)
  end,
  types = { ["locomotive"] = true },
}

-- ---- The panel ----

local function panel()
  local c = CASES[CASE]
  local root = player.gui.left
  if root.bpd_focus then root.bpd_focus.destroy() end
  local f = root.add({ type = "frame", name = "bpd_focus", direction = "vertical", caption = "Test: " .. c.title })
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
  line("Results (recorded automatically)", true)
  for _, r in ipairs(rings) do line("Ring " .. r.name .. ": " .. r.result, false, r.result == "—" and nil or BLUE) end
  line("When done, close the game and tell Claude. Results: script-output\\bpd-m5-focus\\" .. CASE .. ".txt")
end

-- ---- Setup and recording ----

local function ground()
  surface.request_to_generate_chunks({ 20, 20 }, 3)
  surface.force_generate_chunk_requests()
  local area = { { -40, -30 }, { 100, 90 } }
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = area })
  local tiles = {}
  for x = -40, 99 do for y = -30, 89 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
end

local STOCK = { "rail", "rail-signal", "rail-chain-signal", "train-stop", "locomotive", "cargo-wagon" }

script.on_event(defines.events.on_built_entity, function(event)
  local e = event.entity
  local c = CASES[CASE]
  if not (e and e.valid and c and c.types[e.type]) then return end
  local r
  for _, rr in ipairs(rings) do if in_zone(rr, e.position) then r = rr break end end
  local ok, text = pcall(c.built, e, r or { target = { 1e9, 1e9 }, join = { 1e9, 1e9 } })
  text = ok and text or ("error " .. tostring(text))
  if r then r.result = text end
  log("BUILT " .. json({ ring = r and r.name or "none", d = r and r.d, name = e.name, position = { x = e.position.x, y = e.position.y },
    direction = e.direction, orientation = (e.type == "locomotive") and e.orientation or nil, result = text }))
  panel()
end)

script.on_event(defines.events.on_tick, function(event)
  if event.tick ~= 30 then return end
  player = game.players[1]
  surface = game.surfaces.nauvis
  game.forces.player.research_all_technologies()
  surface.always_day = true
  surface.peaceful_mode = true
  game.map_settings.enemy_expansion.enabled = false
  pcall(function()
    local mgs = surface.map_gen_settings
    if mgs.autoplace_controls and mgs.autoplace_controls["enemy-base"] then
      mgs.autoplace_controls["enemy-base"].size = 0
      surface.map_gen_settings = mgs
    end
  end)
  ground()
  for _, e in pairs(surface.find_entities_filtered({ force = "enemy" })) do e.destroy() end
  local c = CASES[CASE]
  if not c then game.print("Unknown case " .. tostring(CASE)); return end
  local ok, err = pcall(c.setup)
  if not ok then game.print("Setup: " .. tostring(err)); log("ERR " .. tostring(err)) end
  for k, name in ipairs(STOCK) do
    pcall(function()
      local chest = create({ name = "infinity-chest", position = { -20 + (k - 1) * 2, -20 } })
      chest.set_infinity_container_filter(1, { name = name, count = prototypes.item[name].stack_size, mode = "exactly" })
    end)
  end
  if not player.character then player.create_character() end
  player.teleport({ 20, -6 }, surface)
  local main = player.get_main_inventory()
  if main then for _, n in ipairs({ "rail-signal", "train-stop", "locomotive" }) do main.insert({ name = n, count = 20 }) end end
  game.forces.player.chart(surface, { { -60, -50 }, { 120, 110 } })
  log("CASE " .. CASE)
  panel()
end)
