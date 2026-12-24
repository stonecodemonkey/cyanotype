-- Blueprint Designer, M5 train session (development use only): docs/m5-plan.md §5 B7. Run as a scenario (see run.ps1).
-- Sets up a sandbox for the stage B session:
--   * everything researched, a character in power armour, infinity chests of rolling stock, fuel and shells;
--   * the user's cases in rows on lab tiles, each with its track, the vehicles the case starts from, refined concrete
--     markers and a label saying what to do. The user does each case and saves the whole area as one blueprint in the
--     game's library; the designer imports it.
--   * by script, far to the east (outside the user's area), B7 items 12 and 13: a diagonal and a curved train exported,
--     pasted flipped both ways and exported again, and every vehicle's selection boxes at four orientations. They are
--     written to script-output/bpd-m5-trains/results.txt (BP <case> <string>, BOX <json>, NOTE, ERR).
-- stations.lua, written by run.ps1 from the user's library, holds the 1-1 to 1-4 Station strings (item 11).

local OUT = "bpd-m5-trains/"
local lines = {}
local player, surface, scratch

local function log(text) lines[#lines + 1] = text end
local function note(text) log("NOTE " .. text) end
local function json(t) return helpers.table_to_json(t) end
local function flush() helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then
    log("ERR " .. label .. " " .. tostring(err))
    game.print("Setup: " .. label .. ": " .. tostring(err))
  end
  return ok, err
end

local ok_stations, STATIONS = pcall(require, "stations")
if not ok_stations then STATIONS = {} end

local function create(spec)
  spec.force = spec.force or "player"
  local e = surface.create_entity(spec)
  if not e then error("could not create " .. spec.name .. " at " .. spec.position[1] .. "," .. spec.position[2]) end
  return e
end

-- ---- Labels and markers ----

local WHITE, BLUE, GOLD = { 1, 1, 1 }, { 0.8, 0.9, 1 }, { 1, 0.8, 0.1 }

local function text(t, pos, color, scale, align)
  rendering.draw_text({ text = t, surface = surface, target = pos, color = color or WHITE, scale = scale or 1.2,
    alignment = align or "left" })
end

-- A case's title and its steps, west of its track.
local function label(x, y, title, steps)
  text(title, { x, y - 3.5 }, GOLD, 1.5)
  for i, s in ipairs(steps) do text(s, { x, y - 3.5 + i * 1.1 }, BLUE, 1.1) end
end

-- A 2 by 2 refined concrete marker centred on (x, y), with a ring and a name (rails and vehicles go over tiles).
local function marker(x, y, name)
  local t = {}
  for tx = math.floor(x - 1), math.floor(x) do
    for ty = math.floor(y - 1), math.floor(y) do t[#t + 1] = { name = "refined-concrete", position = { tx, ty } } end
  end
  surface.set_tiles(t)
  rendering.draw_circle({ color = GOLD, radius = 0.6, width = 3, filled = false, target = { x, y }, surface = surface })
  if name then text(name, { x, y + 1.2 }, GOLD, 1, "center") end
end

-- ---- Track ----

-- Straight east-west track along y (odd), from x0 to x1 (odd), one piece every 2 tiles.
local function track(x0, x1, y)
  for x = x0, x1, 2 do create({ name = "straight-rail", position = { x, y }, direction = 4 }) end
end

-- Chains built by the game's own rail extensions (as tools/m5-probe does).
local function close(a, b) return math.abs(a.x - b.x) < 0.01 and math.abs(a.y - b.y) < 0.01 end
local function end_at(rail, pos)
  for _, d in ipairs({ defines.rail_direction.front, defines.rail_direction.back }) do
    local re = rail.get_rail_end(d)
    if close(re.location.position, pos) then return re end
  end
end
local function end_toward(rail, dx, dy)
  local best, score
  for _, d in ipairs({ defines.rail_direction.front, defines.rail_direction.back }) do
    local re = rail.get_rail_end(d)
    local p = re.location.position
    local s = p.x * dx + p.y * dy
    if not score or s > score then best, score = re, s end
  end
  return best
end
local STRAIGHTS = { ["straight-rail"] = true, ["half-diagonal-rail"] = true }
local CURVES = { ["curved-rail-a"] = true, ["curved-rail-b"] = true }
local function extend(chain, kind)
  local re = chain.re
  local here = re.location.position
  local hx, hy = here.x - chain.prev.x, here.y - chain.prev.y
  local best, bestscore
  for _, x in ipairs(re.get_rail_extensions("rail")) do
    if x.goal.rail_layer == defines.rail_layer.ground then
      local gx, gy = x.goal.position.x - here.x, x.goal.position.y - here.y
      local cross = hx * gy - hy * gx -- y down: negative turns left
      local dot = hx * gx + hy * gy
      local fits = dot > 0 and ((kind == "straight" and STRAIGHTS[x.name])
        or (kind == "left" and CURVES[x.name] and cross < 0) or (kind == "right" and CURVES[x.name] and cross > 0))
      if fits then
        local score = kind == "straight" and math.abs(cross) / (math.sqrt(gx * gx + gy * gy) + 0.001) or 0
        if not bestscore or score < bestscore then best, bestscore = x, score end
      end
    end
  end
  if not best then error("no " .. kind .. " extension from " .. here.x .. "," .. here.y) end
  local rail = surface.find_entity(best.name, best.position)
    or create({ name = best.name, position = best.position, direction = best.direction })
  chain.prev = { x = here.x, y = here.y }
  chain.re = end_at(rail, best.goal.position)
  chain.rails[#chain.rails + 1] = rail
  return rail
end
local function chain_from(rail, dx, dy)
  local re = end_toward(rail, dx, dy)
  local p = re.location.position
  return { re = re, prev = { x = p.x - dx, y = p.y - dy }, rails = { rail } }
end
local function run(chain, kind, n) for _ = 1, n do extend(chain, kind) end end

-- A straight run east from (x, y), a 90° right turn (four curve pieces), and a straight run south.
local function curve_track(x, y)
  local c = chain_from(create({ name = "straight-rail", position = { x, y }, direction = 4 }), 1, 0)
  run(c, "straight", 5); run(c, "right", 4); run(c, "straight", 6)
  return c
end

-- ---- Trains ----

local EAST, WEST = 0.25, 0.75

local function vehicle(name, x, y, o) return create({ name = name, position = { x, y }, orientation = o or EAST }) end

local function schedule(loco, station)
  local sch = loco.train.get_schedule()
  sch.add_record({ station = station .. " load", wait_conditions = { { type = "full" } } })
  sch.add_record({ station = station .. " unload", wait_conditions = { { type = "empty" } } })
end

local function fuel(loco) loco.get_fuel_inventory().insert({ name = "rocket-fuel", count = 5 }) end

-- ---- The user's cases ----

local X0 = 0        -- where the tracks start
local LABEL_X = -50 -- where the labels start
local ROW = 14      -- between rows
local row_y = 1

local function next_row(extra)
  local y = row_y
  row_y = row_y + ROW + (extra or 0)
  return y
end

local function cases()
  -- Item 1: where a vehicle placed by hand stands on straight track.
  local y = next_row()
  track(X0 + 1, X0 + 79, y)
  label(LABEL_X, y, "Case 1: placing by hand (item 1)", {
    "Take a locomotive. With the cursor on each marker, click once: three locomotives.",
    "The markers sit on the track, 1 tile below it and half a tile above it." })
  marker(X0 + 10.5, y, "1a"); marker(X0 + 30, y + 1, "1b"); marker(X0 + 50.3, y - 0.5, "1c")

  -- Item 2: how near a vehicle the hand joins to it.
  local gaps = { 7, 8, 9, 10, 11 }
  for i, gap in ipairs(gaps) do
    local yy = next_row(-8)
    track(X0 + 1, X0 + 41, yy)
    vehicle("locomotive", X0 + 30, yy, EAST)
    marker(X0 + 30 - gap, yy, "2" .. string.char(96 + i) .. ": " .. gap)
    if i == 1 then
      label(LABEL_X, yy, "Case 2: joining (item 2)", {
        "On each of these five tracks, take a cargo wagon and click with the cursor on the marker.",
        "Each marker is that many tiles west of the locomotive's centre (7 is the join spot)." })
    end
  end
  row_y = row_y + 6

  -- Item 3: what R does.
  y = next_row()
  track(X0 + 1, X0 + 79, y)
  label(LABEL_X, y, "Case 3: R (item 3)", {
    "3a: take a locomotive, press R once, and click on marker 3a.",
    "3b: hover the lone locomotive and press R.  3c: hover the train's cargo wagon and press R.",
    "Note what happens each time." })
  marker(X0 + 10, y, "3a")
  vehicle("locomotive", X0 + 30, y, EAST)
  text("3b", { X0 + 30, y + 2 }, GOLD, 1, "center")
  vehicle("locomotive", X0 + 60, y, EAST); vehicle("cargo-wagon", X0 + 53, y, EAST)
  text("3c", { X0 + 53, y + 2 }, GOLD, 1, "center")

  -- Item 4: copy colour from train stop.
  y = next_row()
  track(X0 + 1, X0 + 79, y)
  label(LABEL_X, y, "Case 4: copy colour from train stop (item 4)", {
    "4a: open the locomotive and turn off its copy-colour toggle (beside the colour).",
    "4b and 4c are set by script: a cargo wagon with copy colour on, one given a colour. Leave them." })
  vehicle("locomotive", X0 + 10, y, EAST)
  text("4a", { X0 + 10, y + 2 }, GOLD, 1, "center")
  local w4b = vehicle("cargo-wagon", X0 + 30, y, EAST)
  try("4b copy colour", function() w4b.copy_color_from_train_stop = true end)
  text("4b", { X0 + 30, y + 2 }, GOLD, 1, "center")
  local w4c = vehicle("cargo-wagon", X0 + 50, y, EAST)
  try("4c colour", function() w4c.color = { r = 0.2, g = 0.4, b = 0.9 } end)
  text("4c", { X0 + 50, y + 2 }, GOLD, 1, "center")

  -- Items 5 and 15: two windows to screenshot.
  y = next_row()
  track(X0 + 1, X0 + 79, y)
  label(LABEL_X, y, "Case 5: windows (items 5 and 15)", {
    "5: open the fluid wagon and take a screenshot of its window.",
    "15: open the locomotive (a schedule, no group) and screenshot its window, Schedule tab.",
    "Save both into C:\\My\\factorio\\screenshots." })
  vehicle("fluid-wagon", X0 + 10, y, EAST)
  text("5", { X0 + 10, y + 2 }, GOLD, 1, "center")
  local l15 = vehicle("locomotive", X0 + 30, y, EAST)
  try("15 schedule", schedule, l15, "Case 15")
  text("15", { X0 + 30, y + 2 }, GOLD, 1, "center")

  -- Item 6: artillery wagons.
  y = next_row()
  track(X0 + 1, X0 + 79, y)
  label(LABEL_X, y, "Case 6: artillery wagons (item 6)", {
    "6a: open it and turn Auto targeting off.",
    "6b: open it and put artillery shells in its slot (from the chest by the spawn)." })
  vehicle("artillery-wagon", X0 + 10, y, EAST)
  text("6a", { X0 + 10, y + 2 }, GOLD, 1, "center")
  vehicle("artillery-wagon", X0 + 30, y, EAST)
  text("6b", { X0 + 30, y + 2 }, GOLD, 1, "center")

  -- Item 7: schedules as trains change.
  y = next_row()
  track(X0 + 1, X0 + 79, y)
  label(LABEL_X, y, "Case 7a: a locomotive joins a train with a schedule (item 7)", {
    "Take a locomotive, press R so it faces west, and click on marker 7a (it joins behind the train)." })
  local l7a = vehicle("locomotive", X0 + 30, y, EAST)
  try("7a schedule", schedule, l7a, "Case 7a")
  marker(X0 + 23, y, "7a")

  y = next_row()
  track(X0 + 1, X0 + 79, y)
  label(LABEL_X, y, "Case 7b: two trains with schedules joined (item 7)", {
    "Take a cargo wagon and click on marker 7b, in the gap between the two trains." })
  local l7b1 = vehicle("locomotive", X0 + 40, y, EAST); vehicle("cargo-wagon", X0 + 33, y, EAST)
  try("7b schedule 1", schedule, l7b1, "Case 7b east")
  local l7b2 = vehicle("locomotive", X0 + 12, y, WEST); vehicle("cargo-wagon", X0 + 19, y, EAST)
  try("7b schedule 2", schedule, l7b2, "Case 7b west")
  marker(X0 + 26, y, "7b")

  y = next_row()
  track(X0 + 1, X0 + 79, y)
  label(LABEL_X, y, "Case 7c: a train with a schedule split (item 7)", {
    "Mine the cargo wagon marked 7c (the right button), splitting the train in two." })
  local l7c = vehicle("locomotive", X0 + 40, y, EAST)
  vehicle("cargo-wagon", X0 + 33, y, EAST); vehicle("cargo-wagon", X0 + 26, y, EAST)
  vehicle("locomotive", X0 + 19, y, WEST)
  try("7c schedule", schedule, l7c, "Case 7c")
  text("7c", { X0 + 33, y + 2 }, GOLD, 1, "center")

  -- Item 8: no track.
  y = next_row()
  track(X0 + 1, X0 + 21, y)
  label(LABEL_X, y, "Case 8: no track (item 8)", {
    "8a: mine a rail under the locomotive. Note the game's message, then leave it.",
    "8b: take the blueprint from the chest (a lone locomotive, no track) and paste it on marker 8b.",
    "Note what the game says." })
  vehicle("locomotive", X0 + 10, y, EAST)
  text("8a", { X0 + 10, y + 2 }, GOLD, 1, "center")
  marker(X0 + 40, y, "8b")
  try("8b blueprint", function()
    local chest = create({ name = "wooden-chest", position = { X0 + 30.5, y + 3.5 } })
    track(X0 + 65, X0 + 75, y) -- a scrap track and locomotive, copied and removed
    local loco = vehicle("locomotive", X0 + 70, y, EAST)
    local stack = scratch[1]
    stack.set_stack({ name = "blueprint" })
    stack.create_blueprint({ surface = surface, force = "player", area = { { X0 + 66, y - 3 }, { X0 + 74, y + 3 } },
      include_trains = true })
    local kept = {}
    for _, e in ipairs(stack.get_blueprint_entities() or {}) do
      if e.name == "locomotive" then e.entity_number = 1; kept[#kept + 1] = e end
    end
    stack.set_blueprint_entities(kept)
    stack.label = "Case 8b: a locomotive, no track"
    if chest.insert(stack) == 0 then note("8b: the blueprint didn't go into the chest") end
    loco.destroy()
    for _, r in pairs(surface.find_entities_filtered({ area = { { X0 + 63, y - 3 }, { X0 + 77, y + 3 } }, name = "straight-rail" })) do
      r.destroy()
    end
  end)

  -- Item 9: settings paste between rolling stock.
  y = next_row()
  track(X0 + 1, X0 + 79, y)
  label(LABEL_X, y, "Case 9: Shift+right, Shift+left (item 9)", {
    "In each pair, Shift+right-click on A, then Shift+left-click on B.",
    "9: cargo wagons (A has filters and a limit).  9': locomotives (A is blue).  9'': the stop's colour onto a locomotive." })
  local a9 = vehicle("cargo-wagon", X0 + 8, y, EAST)
  try("9 filters", function()
    local inv = a9.get_inventory(defines.inventory.cargo_wagon)
    inv.set_filter(1, "iron-plate"); inv.set_filter(2, "copper-plate"); inv.set_bar(11)
  end)
  vehicle("cargo-wagon", X0 + 18, y, EAST)
  text("9 A", { X0 + 8, y + 2 }, GOLD, 1, "center"); text("9 B", { X0 + 18, y + 2 }, GOLD, 1, "center")
  local a9l = vehicle("locomotive", X0 + 32, y, EAST)
  try("9' colour", function() a9l.color = { r = 0.1, g = 0.3, b = 1 } end)
  vehicle("locomotive", X0 + 44, y, EAST)
  text("9' A", { X0 + 32, y + 2 }, GOLD, 1, "center"); text("9' B", { X0 + 44, y + 2 }, GOLD, 1, "center")
  try("9'' stop", function()
    local stop = create({ name = "train-stop", position = { X0 + 59, y + 2 }, direction = 4 })
    stop.color = { r = 0.1, g = 0.9, b = 0.2 }
    stop.backer_name = "Case 9 green"
  end)
  vehicle("locomotive", X0 + 70, y, EAST)
  text("9'' A (the stop)", { X0 + 59, y + 4 }, GOLD, 1, "center"); text("9'' B", { X0 + 70, y + 2 }, GOLD, 1, "center")

  -- Item 16: fast replace between kinds. The placed vehicles face west, so the hand's facing and the old one's differ.
  y = next_row()
  track(X0 + 1, X0 + 79, y)
  label(LABEL_X, y, "Case 16: fast replace (item 16)", {
    "16a: take a cargo wagon and click on the locomotive marked 16a (it has a schedule and a colour).",
    "16b: take a locomotive and click on the cargo wagon marked 16b (filters and a limit).",
    "Both placed ones face west. Note whether each replaces, and which way the new one faces." })
  local l16 = vehicle("locomotive", X0 + 10, y, WEST); vehicle("cargo-wagon", X0 + 17, y, WEST)
  try("16a schedule", schedule, l16, "Case 16")
  try("16a colour", function() l16.color = { r = 0.9, g = 0.5, b = 0.1 } end)
  text("16a", { X0 + 10, y + 2 }, GOLD, 1, "center")
  local w16 = vehicle("cargo-wagon", X0 + 40, y, WEST)
  try("16b filters", function()
    local inv = w16.get_inventory(defines.inventory.cargo_wagon)
    inv.set_filter(1, "stone"); inv.set_bar(5)
  end)
  text("16b", { X0 + 40, y + 2 }, GOLD, 1, "center")

  -- Item 14: a vehicle over a gate.
  y = next_row()
  track(X0 + 1, X0 + 41, y)
  label(LABEL_X, y, "Case 14: a gate across the track (item 14)", {
    "Take a locomotive and click on marker 14, over the gate. Note whether it is placed." })
  try("14 gate", function()
    for ty = y - 4, y + 3 do
      local pos = { X0 + 20.5, ty + 0.5 }
      local on_track = ty >= y - 2 and ty <= y + 1
      if on_track then
        local g
        for _, d in ipairs({ 0, 4 }) do
          if not g and surface.can_place_entity({ name = "gate", position = pos, direction = d, force = "player" }) then
            g = create({ name = "gate", position = pos, direction = d })
            note("14: gate at " .. pos[1] .. "," .. pos[2] .. " direction " .. d)
          end
        end
        if not g then note("14: no gate at " .. pos[1] .. "," .. pos[2]) end
      else
        create({ name = "stone-wall", position = pos })
      end
    end
  end)
  marker(X0 + 20.5, y + 4.5, nil)
  text("14 (cursor on the gate, at the marker's x)", { X0 + 20.5, y + 6 }, GOLD, 1, "center")

  -- Item 17: wires and tiles in the same blueprint.
  y = next_row()
  track(X0 + 1, X0 + 41, y)
  label(LABEL_X, y, "Case 17: a train, wires and tiles (item 17)", {
    "Nothing to do: the train, the red-wired poles and the concrete go in the one blueprint." })
  vehicle("locomotive", X0 + 20, y, EAST); vehicle("cargo-wagon", X0 + 13, y, EAST)
  try("17 poles", function()
    local p1 = create({ name = "medium-electric-pole", position = { X0 + 30.5, y + 4.5 } })
    local p2 = create({ name = "medium-electric-pole", position = { X0 + 36.5, y + 4.5 } })
    p1.get_wire_connector(defines.wire_connector_id.circuit_red, true)
      .connect_to(p2.get_wire_connector(defines.wire_connector_id.circuit_red, true))
    local t = {}
    for tx = X0 + 30, X0 + 37 do for ty = y + 6, y + 7 do t[#t + 1] = { name = "concrete", position = { tx, ty } } end end
    surface.set_tiles(t)
  end)

  -- Items 1 (curves) and 10: vehicles on a curve.
  y = next_row(14)
  label(LABEL_X, y, "Case 10: trains on a curve (items 1 and 10)", {
    "10a: take a locomotive and click on marker 10a, on the curve.",
    "10b: on the second curve, place a locomotive at marker 10b, then two cargo wagons behind it along the curve." })
  try("10a curve", function()
    local c = curve_track(X0 + 1, y)
    local mid = c.rails[8].position
    marker(mid.x, mid.y, "10a")
  end)
  try("10b curve", function()
    local c = curve_track(X0 + 51, y)
    local mid = c.rails[9].position
    marker(mid.x, mid.y, "10b")
  end)
  row_y = row_y + 24

  -- Item 11 and the stage B check: the user's 1-1 to 1-4 Stations.
  y = next_row()
  label(LABEL_X, y, "Case 11: the stations (item 11, the stage B check)", {
    "On each station, place a train by hand from its west end: 1-1 a locomotive and a cargo wagon,",
    "1-2 a locomotive and two, 1-3 three, 1-4 four." })
  for i = 1, 4 do
    local s = STATIONS[i]
    local yy = y + (i - 1) * 10
    if s then
      try("11 station " .. i, function()
        local stack = scratch[1]
        stack.set_stack({ name = "blueprint" })
        if stack.import_stack(s) ~= 0 then error("import failed") end
        stack.build_blueprint({ surface = surface, force = "player", position = { X0 + 30, yy },
          build_mode = defines.build_mode.forced })
        for _, g in pairs(surface.find_entities_filtered({ area = { { X0 - 10, yy - 5 }, { X0 + 80, yy + 5 } }, name = "entity-ghost" })) do
          g.revive()
        end
      end)
      text("1-" .. i .. " Station", { X0 - 6, yy - 1 }, GOLD, 1.2, "right")
    else
      text("1-" .. i .. " Station: not found in the library", { X0, yy }, { 1, 0.4, 0.4 }, 1.2)
    end
  end
  row_y = y + 40
  return row_y
end

-- ---- By script: items 12 and 13, far to the east ----

local SX, SY = 400, 0

local function export(case, area)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = area, include_trains = true, include_fuel = true,
    include_station_names = true })
  local ok, s = pcall(stack.export_stack)
  log("BP " .. case .. " " .. (ok and s or ("failed: " .. tostring(s))))
  return ok and s or nil
end

local scripted = {}

local function by_script_build()
  -- Item 12: a diagonal train and a curved train.
  try("12 diagonal", function()
    local c = chain_from(create({ name = "straight-rail", position = { SX, SY + 40 }, direction = 2 }), 1, -1)
    run(c, "straight", 15)
    local a = c.rails[10].position
    local loco = vehicle("locomotive", a.x, a.y, 0.125)
    local w = vehicle("cargo-wagon", a.x - 4.95, a.y + 4.95, 0.125)
    log("NOTE 12 diagonal: locomotive at " .. json(loco.position) .. ", wagon at " .. json(w.position) ..
      ", carriages " .. #loco.train.carriages)
    scripted.diagonal = { { SX - 8, SY - 8 }, { SX + 40, SY + 48 } }
  end)
  try("12 curve", function()
    local c = curve_track(SX + 101, SY + 1)
    local p = c.rails[8].position
    local loco = vehicle("locomotive", p.x, p.y, 0.3)
    log("NOTE 12 curve: locomotive at " .. json(loco.position) .. " orientation " .. loco.orientation)
    scripted.curve = { { SX + 92, SY - 8 }, { SX + 150, SY + 50 } }
  end)

  -- Item 13: each vehicle's selection boxes at four orientations, on its own track.
  try("13 boxes", function()
    local tracks = {
      [0] = function(x, y) for yy = y - 9, y + 9, 2 do create({ name = "straight-rail", position = { x, yy }, direction = 0 }) end end,
      [0.25] = function(x, y) for xx = x - 9, x + 9, 2 do create({ name = "straight-rail", position = { xx, y }, direction = 4 }) end end,
      [0.125] = function(x, y)
        local c = chain_from(create({ name = "straight-rail", position = { x, y }, direction = 2 }), 1, -1)
        run(c, "straight", 6)
        local b = chain_from(c.rails[1], -1, 1)
        run(b, "straight", 6)
      end,
    }
    local cx, cy = SX + 201, SY + 1
    tracks[0](cx, cy); tracks[0.25](cx + 30, cy); tracks[0.125](cx + 59, cy + 1)
    local at = { [0] = { cx, cy }, [0.5] = { cx, cy }, [0.25] = { cx + 30, cy }, [0.125] = { cx + 59, cy + 1 } }
    for _, name in ipairs({ "locomotive", "cargo-wagon", "fluid-wagon", "artillery-wagon" }) do
      for _, o in ipairs({ 0, 0.125, 0.25, 0.5 }) do
        local ok, e = pcall(vehicle, name, at[o][1], at[o][2], o)
        if ok then
          log("BOX " .. json({ name = name, asked = o, orientation = e.orientation, position = e.position,
            selection_box = e.selection_box, secondary_selection_box = e.secondary_selection_box,
            bounding_box = e.bounding_box }))
          e.destroy()
        else
          log("BOX " .. json({ name = name, asked = o, refused = tostring(e) }))
        end
      end
    end
  end)
end

-- Exports the item 12 trains, then pastes each flipped both ways (ghosts) and exports again.
local function by_script_flip()
  local paste_y = SY + 120
  for _, case in ipairs({ "diagonal", "curve" }) do
    local area = scripted[case]
    if area then
      local s = export("12-" .. case, area)
      if s then
        for k, flip in ipairs({ { "flip-h", true, false }, { "flip-v", false, true } }) do
          try("12 " .. case .. " " .. flip[1], function()
            local at = { area[1][1] + 20, paste_y + (k - 1) * 70 + (case == "curve" and 140 or 0) }
            player.clear_cursor()
            local cs = player.cursor_stack
            cs.set_stack({ name = "blueprint" })
            if cs.import_stack(s) ~= 0 then error("import failed") end
            player.build_from_cursor({ position = at, flip_horizontal = flip[2], flip_vertical = flip[3],
              build_mode = defines.build_mode.forced })
            player.clear_cursor()
            export("12-" .. case .. "-" .. flip[1], { { at[1] - 35, at[2] - 35 }, { at[1] + 35, at[2] + 35 } })
          end)
        end
      end
    end
  end
end

-- ---- Setup ----

local STOCK = {
  "locomotive", "cargo-wagon", "fluid-wagon", "artillery-wagon", "rail", "rocket-fuel", "nuclear-fuel", "coal",
  "artillery-shell", "train-stop", "rail-signal", "iron-plate",
}

local function ground(left, top, right, bottom)
  local s = surface
  s.request_to_generate_chunks({ (left + right) / 2, (top + bottom) / 2 },
    math.ceil(math.max(right - left, bottom - top) / 64) + 1)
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
end

local function kit()
  if not player.character then player.create_character() end
  player.teleport({ -20, -8 }, surface)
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
    main.insert({ name = "locomotive", count = 20 })
    main.insert({ name = "cargo-wagon", count = 20 })
    main.insert({ name = "artillery-shell", count = 20 })
    main.insert({ name = "rail", count = 200 })
  end
end

script.on_event(defines.events.on_tick, function(event)
  local t = event.tick
  if t == 30 then
    player = game.players[1]
    surface = game.surfaces.nauvis
    scratch = game.create_inventory(1)
    game.forces.player.research_all_technologies()
    surface.always_day = true
    surface.peaceful_mode = true
    game.map_settings.enemy_expansion.enabled = false
    game.map_settings.pollution.enabled = false
    try("god", function() player.set_controller({ type = defines.controllers.god }) end)
    -- No enemies: peaceful mode doesn't stop an artillery wagon with shells from starting a fight.
    try("no enemies", function()
      local mgs = surface.map_gen_settings
      if mgs.autoplace_controls and mgs.autoplace_controls["enemy-base"] then
        mgs.autoplace_controls["enemy-base"].size = 0
        surface.map_gen_settings = mgs
      end
    end)
    ground(-90, -30, 140, 330)
    ground(SX - 20, SY - 20, SX + 300, SY + 400)
    try("script items", by_script_build)
  elseif t == 32 then
    try("flips", by_script_flip)
    flush()
  elseif t == 34 then
    try("cases", cases)
    -- Infinity chests of stock by the spawn, always full.
    for k, name in ipairs(STOCK) do
      try("chest " .. name, function()
        local chest = create({ name = "infinity-chest", position = { -40 + (k - 1) % 6 * 2, -20 + math.floor((k - 1) / 6) * 2 } })
        chest.set_infinity_container_filter(1, { name = name, count = prototypes.item[name].stack_size, mode = "exactly" })
      end)
    end
    text("Stock (always full)", { -35, -23 }, WHITE, 1.5, "center")
    try("kit", kit)
    -- No fog of war: chart everything generated, so map view shows the cases for screenshots and blueprints.
    try("clear enemies", function()
      for _, e in pairs(surface.find_entities_filtered({ force = "enemy" })) do e.destroy() end
    end)
    try("chart", function()
      game.forces.player.chart(surface, { { -150, -80 }, { SX + 340, SY + 440 } })
      game.forces.player.chart_all(surface)
    end)
    flush()
    game.print("Train session ready. The cases run south from here, labels on the left. When done, save one blueprint " ..
      "of the whole area (x -90 to 140, y -30 to " .. row_y .. ") in your library, with tiles, and close the game.")
  end
end)
