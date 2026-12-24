-- Blueprint Designer M5 probe (development use only): docs/m5-plan.md §3.1. Run as a scenario (see run.ps1).
-- Builds rail pieces, trains, signals and stops by script on lab tiles, measures them through the API, exports
-- blueprints, takes screenshots, and drives a train round a loop. Writes under script-output/bpd-m5-probe/:
--   results.txt  one record a line, by its first word:
--                GEO  <json>  a piece: name, direction, position, rail_length, bounding_box, and each end's
--                             location, signal spots and extensions                          (§3.1 item 1)
--                SNAP <json>  a locomotive created at a point on track: where it went           (item 2)
--                DRV  <json>  each vehicle's position and orientation, every 2 ticks round the loop (item 2)
--                BP   <case> <string>  an exported blueprint                                (items 7, 12)
--                OVL, STOP, SUP <json>  can_place_entity answers                            (items 9, 10, 11)
--                LEG  <json>  what a 1.1 string imports as                                  (item 12)
--                SHOT <file> <what>, NOTE ..., ERR <label> <error>
--   *.png        screenshots (items 3–6; the windows, item 8)
--   done.txt     written last

local OUT = "bpd-m5-probe/"
local lines = {}
local scratch, player, surface
local GROUND, ELEVATED

local function log(text) lines[#lines + 1] = text end
local function note(text) log("NOTE " .. text) end
local function json(t) return helpers.table_to_json(t) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end
local function flush() helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end

local function create(spec)
  spec.force = spec.force or "player"
  local e = surface.create_entity(spec)
  if not e then error("could not create " .. spec.name .. " at " .. spec.position[1] .. "," .. spec.position[2]) end
  return e
end

local function export(case, area, extra)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  local opts = { surface = surface, force = "player", area = area, include_station_names = true, include_trains = true,
    include_fuel = true, always_include_tiles = false }
  if extra then for k, v in pairs(extra) do opts[k] = v end end
  stack.create_blueprint(opts)
  local ok, text = pcall(stack.export_stack)
  log("BP " .. case .. " " .. (ok and text or ("failed: " .. tostring(text))))
  return ok and text or nil
end

local function shot(file, what, spec)
  spec.path = OUT .. file
  spec.surface = spec.surface or surface
  spec.anti_alias = true
  spec.show_entity_info = spec.show_entity_info or false
  if try("shot " .. file, game.take_screenshot, spec) then log("SHOT " .. file .. " " .. what) end
end

-- ---- Rail ends and chaining by the game's own extensions ----

local function loc(l) -- a RailLocation as plain data
  if not l then return nil end
  return { position = { x = l.position.x, y = l.position.y }, direction = l.direction,
    layer = (l.rail_layer == ELEVATED) and "elevated" or "ground" }
end

local function ends_of(rail)
  local out = {}
  for _, d in ipairs({ "front", "back" }) do
    local re = rail.get_rail_end(defines.rail_direction[d])
    local item = { which = d, location = loc(re.location),
      in_signal = loc(re.in_signal_location), out_signal = loc(re.out_signal_location),
      alt_in_signal = loc(re.alternative_in_signal_location), alt_out_signal = loc(re.alternative_out_signal_location),
      extensions = {} }
    local ok, exts = pcall(re.get_rail_extensions, "rail")
    if ok then
      for _, x in ipairs(exts) do
        item.extensions[#item.extensions + 1] = { name = x.name, position = { x = x.position.x, y = x.position.y },
          direction = x.direction, goal = loc(x.goal) }
      end
    else item.extensions_error = tostring(exts) end
    local okr, rexts = pcall(re.get_rail_extensions, "rail-ramp")
    if okr then
      item.ramp_extensions = {}
      for _, x in ipairs(rexts) do
        item.ramp_extensions[#item.ramp_extensions + 1] = { name = x.name, position = { x = x.position.x, y = x.position.y },
          direction = x.direction, goal = loc(x.goal) }
      end
    end
    out[#out + 1] = item
  end
  return out
end

local function close(a, b) return math.abs(a.x - b.x) < 0.01 and math.abs(a.y - b.y) < 0.01 end

-- The end of `rail` at `pos`.
local function end_at(rail, pos)
  for _, d in ipairs({ defines.rail_direction.front, defines.rail_direction.back }) do
    local re = rail.get_rail_end(d)
    if close(re.location.position, pos) then return re end
  end
end

-- The end of `rail` farthest along (dx, dy): to start a chain heading that way.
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

local STRAIGHTS = { ["straight-rail"] = true, ["half-diagonal-rail"] = true,
  ["elevated-straight-rail"] = true, ["elevated-half-diagonal-rail"] = true }
local CURVES = { ["curved-rail-a"] = true, ["curved-rail-b"] = true,
  ["elevated-curved-rail-a"] = true, ["elevated-curved-rail-b"] = true }

-- A chain: `re` is the end to build from, `prev` a point behind it (for the heading).
-- kind: "straight" (the straightest straight piece), "left" or "right" (a curve to that side).
local function extend(chain, kind)
  local re = chain.re
  local here = re.location.position
  local hx, hy = here.x - chain.prev.x, here.y - chain.prev.y
  local layer = re.location.rail_layer
  local best, bestscore
  for _, x in ipairs(re.get_rail_extensions("rail")) do
    if x.goal.rail_layer == layer then
      local gx, gy = x.goal.position.x - here.x, x.goal.position.y - here.y
      local cross = hx * gy - hy * gx -- screen coordinates, y down: negative turns left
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
  local spec = { name = best.name, position = best.position, direction = best.direction }
  local rail = surface.find_entity(best.name, best.position)
  if not rail then rail = create(spec) end
  chain.prev = { x = here.x, y = here.y }
  chain.re = end_at(rail, best.goal.position)
  if not chain.re then error("the new " .. best.name .. " has no end at its goal") end
  chain.rails[#chain.rails + 1] = rail
  return rail
end

local function start_chain(rail, dx, dy)
  local re = end_toward(rail, dx, dy)
  local p = re.location.position
  return { re = re, prev = { x = p.x - dx, y = p.y - dy }, rails = { rail } }
end

local function run(chain, kind, n) for _ = 1, n do extend(chain, kind) end end

-- ---- §3.1 item 1: geometry ----

local PIECES = {
  { "straight-rail", { 0, 2, 4, 6 } }, { "half-diagonal-rail", { 0, 2, 4, 6 } },
  { "curved-rail-a", { 0, 2, 4, 6, 8, 10, 12, 14 } }, { "curved-rail-b", { 0, 2, 4, 6, 8, 10, 12, 14 } },
  { "elevated-straight-rail", { 0, 2, 4, 6 } }, { "elevated-half-diagonal-rail", { 0, 2, 4, 6 } },
  { "elevated-curved-rail-a", { 0, 2, 4, 6, 8, 10, 12, 14 } }, { "elevated-curved-rail-b", { 0, 2, 4, 6, 8, 10, 12, 14 } },
  { "rail-ramp", { 0, 4, 8, 12 } },
}
local PARITIES = { { 1, 1 }, { 0, 0 }, { 1, 0 }, { 0, 1 } }

local geo_rails = {}

local function geometry()
  local cell = 0
  for row, piece in ipairs(PIECES) do
    local name, dirs = piece[1], piece[2]
    for i, dir in ipairs(dirs) do
      local cx, cy = (i - 1) * 16 + 8, (row - 1) * 16 + 8
      if name == "rail-ramp" then cx, cy = (i - 1) * 24 + 12, (row - 1) * 16 + 12 end
      local rail, tried = nil, {}
      for _, par in ipairs(PARITIES) do
        local ok, e = pcall(create, { name = name, position = { cx + par[1], cy + par[2] }, direction = dir })
        if ok then rail = e; break else tried[#tried + 1] = tostring(e) end
      end
      if not rail then
        log("ERR geometry " .. name .. " " .. dir .. " " .. table.concat(tried, " | "))
      else
        try("geometry " .. name .. " " .. dir, function()
          local bb = rail.bounding_box
          log("GEO " .. json({ name = name, direction = dir, asked = { cx, cy },
            position = { x = rail.position.x, y = rail.position.y }, entity_direction = rail.direction,
            rail_length = rail.rail_length, bounding_box = bb, selection_box = rail.selection_box,
            ends = ends_of(rail) }))
        end)
        geo_rails[#geo_rails + 1] = rail
      end
      cell = cell + 1
    end
  end
  note("geometry: " .. #geo_rails .. " pieces of " .. cell)
  -- An end with no rail beyond it shows the rail endings; a ghost too (§3.1 item 3).
  try("ghost rails", function()
    create({ name = "entity-ghost", inner_name = "straight-rail", position = { 451, 151 }, direction = 0 })
    create({ name = "entity-ghost", inner_name = "curved-rail-a", position = { 461, 150 }, direction = 0 })
    create({ name = "entity-ghost", inner_name = "half-diagonal-rail", position = { 471, 151 }, direction = 2 })
    create({ name = "entity-ghost", inner_name = "rail-signal", position = { 449.5, 151.5 }, direction = 8 })
    create({ name = "entity-ghost", inner_name = "train-stop", position = { 455, 161 }, direction = 0 })
  end)
end

-- ---- Long runs: variations, signals, a stop (§3.1 items 4–6) ----

local long_chain, diag_chain, elev_chain

local function runs()
  try("long straight", function()
    long_chain = start_chain(create({ name = "straight-rail", position = { 1, 151 }, direction = 4 }), 1, 0)
    run(long_chain, "straight", 29)
  end)
  try("diagonal run", function()
    diag_chain = start_chain(create({ name = "straight-rail", position = { 150, 190 }, direction = 2 }), 1, -1)
    run(diag_chain, "straight", 19)
  end)
  try("curve run", function()
    -- an S of every curve kind on its own, for the variations: left 90°, straight, right 90°
    local c = start_chain(create({ name = "straight-rail", position = { 1, 181 }, direction = 4 }), 1, 0)
    run(c, "straight", 2); run(c, "left", 4); run(c, "straight", 3); run(c, "right", 4); run(c, "straight", 2)
    run(c, "left", 2); run(c, "straight", 3); run(c, "right", 2); run(c, "straight", 2)
  end)
  try("lane change", function()
    -- the shallow lane change (half-diagonals) and the 45° S-bend
    local c = start_chain(create({ name = "straight-rail", position = { 61, 181 }, direction = 4 }), 1, 0)
    run(c, "straight", 1); run(c, "left", 1); run(c, "straight", 2); run(c, "right", 1); run(c, "straight", 3)
    run(c, "left", 2); run(c, "straight", 1); run(c, "right", 2); run(c, "straight", 2)
  end)
  try("elevated run", function()
    elev_chain = start_chain(create({ name = "elevated-straight-rail", position = { 301, 301 }, direction = 4 }), 1, 0)
    run(elev_chain, "straight", 14)
    run(elev_chain, "left", 4); run(elev_chain, "straight", 4)
  end)
end

local function place_signal(name, l)
  if not l then return nil end
  return create({ name = name, position = l.position, direction = l.direction, rail_layer = l.rail_layer })
end

local function signals_and_stop()
  -- Signals at their spots on straight, diagonal, curved and elevated track, both kinds, in both travel
  -- directions; alternative spots where there are any. Each placed one is logged with the spot it took.
  local function on(chain, label, picks)
    if not chain then return end
    for _, i in ipairs(picks) do
      local rail = chain.rails[i]
      if rail and rail.valid then
        for _, d in ipairs({ defines.rail_direction.front, defines.rail_direction.back }) do
          local re = rail.get_rail_end(d)
          for _, spot in ipairs({ "in_signal_location", "out_signal_location", "alternative_in_signal_location" }) do
            local l = re[spot]
            if l and #surface.find_entities_filtered({ position = l.position, radius = 0.3, type = { "rail-signal", "rail-chain-signal" } }) == 0 then
              local kind = (i % 2 == 0) and "rail-chain-signal" or "rail-signal"
              local ok, s = pcall(place_signal, kind, l)
              log("NOTE signal " .. label .. " piece " .. i .. " " .. spot .. " " .. kind .. " " ..
                (ok and json({ position = { x = s.position.x, y = s.position.y }, direction = s.direction }) or ("failed " .. tostring(s))))
              break
            end
          end
        end
      end
    end
  end
  on(long_chain, "straight", { 5, 12 })
  on(diag_chain, "diagonal", { 4, 9 })
  on(elev_chain, "elevated", { 4, 9, 17 })
  -- curved: on the curve run's pieces (found by name near it)
  try("curve signals", function()
    local curves = surface.find_entities_filtered({ area = { { 0, 150 }, { 60, 200 } }, name = { "curved-rail-a", "curved-rail-b" } })
    on({ rails = curves }, "curved", { 1, 2, 3, 6 })
  end)
  try("stop", function()
    -- an east stop 2 tiles south of the rail's centre line (research §2), named and coloured
    local rail = long_chain.rails[20]
    local st = create({ name = "train-stop", position = { rail.position.x, rail.position.y + 2 }, direction = 4 })
    st.backer_name = "Probe stop"
    st.color = { r = 0.2, g = 0.6, b = 1 }
    log("NOTE stop " .. json({ rail = { x = rail.position.x, y = rail.position.y }, stop = { x = st.position.x, y = st.position.y }, direction = st.direction }))
  end)
end

-- ---- §3.1 item 7: trains on a loop, exported; item 2: the loop driven ----

local train_parts = {}
local loop_box

local function loop_and_train()
  -- A rounded square: each side 20 straight pieces, each corner four left curves (A, B, B, A).
  local x0, y0 = 221, 201
  local c = start_chain(create({ name = "straight-rail", position = { x0, y0 }, direction = 4 }), 1, 0)
  for _ = 1, 4 do run(c, "straight", 19); run(c, "left", 4); run(c, "straight", 0) end
  note("loop: " .. #c.rails .. " pieces")
  local minx, miny, maxx, maxy = 1e9, 1e9, -1e9, -1e9
  for _, r in ipairs(c.rails) do
    local p = r.position
    minx, miny, maxx, maxy = math.min(minx, p.x), math.min(miny, p.y), math.max(maxx, p.x), math.max(maxy, p.y)
  end
  loop_box = { { minx - 8, miny - 8 }, { maxx + 8, maxy + 8 } }
  note("loop box " .. json(loop_box))

  -- The train on the south side, heading east: locomotive, cargo, fluid, artillery, locomotive (backwards).
  local front_x = x0 + 30
  local specs = {
    { name = "locomotive", x = front_x, o = 0.25 },
    { name = "cargo-wagon", x = front_x - 7, o = 0.25 },
    { name = "fluid-wagon", x = front_x - 14, o = 0.25 },
    { name = "artillery-wagon", x = front_x - 21, o = 0.25 },
    { name = "locomotive", x = front_x - 28, o = 0.75 },
  }
  for _, s in ipairs(specs) do
    try("train " .. s.name, function()
      local e = create({ name = s.name, position = { s.x, y0 }, orientation = s.o })
      train_parts[#train_parts + 1] = e
      log("SNAP " .. json({ case = "train", name = s.name, asked = { s.x, y0 }, asked_orientation = s.o,
        position = { x = e.position.x, y = e.position.y }, orientation = e.orientation }))
    end)
  end
  local loco = train_parts[1]
  if not loco then return end
  try("fuel", function()
    for _, e in ipairs(train_parts) do
      if e.type == "locomotive" then e.get_fuel_inventory().insert({ name = "coal", count = 50 }) end
    end
  end)
  try("colour", function() loco.color = { r = 0.9, g = 0.1, b = 0.1 } end)
  try("cargo filters", function()
    local inv = train_parts[2].get_inventory(defines.inventory.cargo_wagon)
    inv.set_filter(1, "iron-plate"); inv.set_filter(2, "copper-plate"); inv.set_bar(11)
  end)
  log("NOTE stock connections " .. json({ count = #loco.train.carriages }))
  try("schedule", function()
    local train = loco.train
    local sch = train.get_schedule()
    sch.add_record({ station = "Probe load", wait_conditions = { { type = "full" }, { type = "time", ticks = 600, compare_type = "or" } } })
    sch.add_record({ station = "Probe unload", wait_conditions = { { type = "empty" }, { type = "inactivity", ticks = 300 } } })
    sch.add_record({ station = "Probe depot", wait_conditions = { { type = "circuit",
      condition = { first_signal = { type = "virtual", name = "signal-A" }, comparator = ">", constant = 0 } } } })
    sch.add_interrupt({ name = "Probe refuel",
      conditions = { { type = "fuel_item_count_any", condition = { first_signal = { type = "item", name = "coal" }, comparator = "<", constant = 10 } } },
      targets = { { station = "Probe fuel", wait_conditions = { { type = "time", ticks = 300 } } } } })
  end)
  try("group", function() loco.train.group = "Probe group" end)

  export("train-straight", loop_box)

  -- A locomotive and wagon on the diagonal run and the wagon's snap to it (§3.1 item 7, diagonal).
  try("diagonal train", function()
    local mid = diag_chain.rails[10].position
    local e = create({ name = "locomotive", position = { mid.x, mid.y }, orientation = 0.125 })
    log("SNAP " .. json({ case = "diagonal", name = "locomotive", asked = { mid.x, mid.y }, asked_orientation = 0.125,
      position = { x = e.position.x, y = e.position.y }, orientation = e.orientation }))
    export("train-diagonal", { { 140, 120 }, { 210, 200 } })
  end)

  -- A ramp with ground track below and elevated above, and a wagon on it (§3.1 item 7, ramp).
  try("ramp train", function()
    local ramp = create({ name = "rail-ramp", position = { 160, 261 }, direction = 4 })
    log("GEO " .. json({ name = "rail-ramp (ramp train)", direction = 4, position = { x = ramp.position.x, y = ramp.position.y }, ends = ends_of(ramp) }))
    local low = start_chain(ramp, -1, 0); run(low, "straight", 6)
    local high = start_chain(ramp, 1, 0); run(high, "straight", 6)
    local w = create({ name = "cargo-wagon", position = { ramp.position.x, ramp.position.y }, orientation = 0.25 })
    log("SNAP " .. json({ case = "ramp", name = "cargo-wagon", position = { x = w.position.x, y = w.position.y }, orientation = w.orientation }))
    export("train-ramp", { { 130, 245 }, { 200, 280 } })
  end)
end

-- Snapping: a locomotive created at points across straight and curved track (§3.1 item 2).
local function snapping()
  local function probe(label, rail, dx, dy)
    local p = { rail.position.x + dx, rail.position.y + dy }
    for _, o in ipairs({ 0, 0.125, 0.25 }) do
      local ok, e = pcall(create, { name = "locomotive", position = p, orientation = o })
      if ok then
        log("SNAP " .. json({ case = label, asked = p, asked_orientation = o,
          position = { x = e.position.x, y = e.position.y }, orientation = e.orientation }))
        e.destroy()
      else
        log("SNAP " .. json({ case = label, asked = p, asked_orientation = o, refused = tostring(e) }))
      end
    end
  end
  try("snap straight", function()
    for _, d in ipairs({ 0, 0.25, 0.5, 0.75, 1, 1.5 }) do probe("straight+" .. d, long_chain.rails[8], d, 0.3) end
  end)
  try("snap curve run", function()
    local curves = surface.find_entities_filtered({ area = { { 0, 150 }, { 60, 200 } }, name = { "curved-rail-a", "curved-rail-b" } })
    for i = 1, math.min(4, #curves) do
      for _, d in ipairs({ -1, -0.5, 0, 0.5, 1 }) do probe("curve " .. curves[i].name .. " " .. curves[i].direction .. " +" .. d, curves[i], d, d) end
    end
  end)
end

-- Item 7: the train blueprint pasted back, turned and flipped, and exported again.
local function round_trip(text)
  if not text then return end
  local cases = {
    { "paste", nil, false, false, { 160, 430 } },
    { "turned-east", defines.direction.east, false, false, { 260, 430 } },
    { "flip-h", nil, true, false, { 360, 430 } },
    { "flip-v", nil, false, true, { 460, 430 } },
  }
  for _, c in ipairs(cases) do
    try("round trip " .. c[1], function()
      player.clear_cursor()
      local cs = player.cursor_stack
      cs.set_stack({ name = "blueprint" })
      if cs.import_stack(text) ~= 0 then error("import failed") end
      player.build_from_cursor({ position = c[5], direction = c[2], flip_horizontal = c[3], flip_vertical = c[4],
        build_mode = defines.build_mode.forced })
      player.clear_cursor()
      local x, y = c[5][1], c[5][2]
      export("train-" .. c[1], { { x - 50, y - 50 }, { x + 50, y + 50 } })
    end)
  end
end

-- ---- Items 9–11: placement answers ----

local function can(name, pos, dir, extra)
  local spec = { name = name, position = pos, direction = dir or 0, force = "player" }
  if extra then for k, v in pairs(extra) do spec[k] = v end end
  spec.build_check_type = defines.build_check_type.manual
  local m = surface.can_place_entity(spec)
  spec.build_check_type = defines.build_check_type.blueprint_ghost
  local g = surface.can_place_entity(spec)
  return { manual = m, ghost = g }
end

local function overlaps()
  local base = { 1, 201 }
  local function cell(i) return { base[1] + (i % 6) * 16, base[2] + math.floor(i / 6) * 16 } end
  local cases = {
    { "crossing straight", function(p) create({ name = "straight-rail", position = p, direction = 4 }); return can("straight-rail", p, 0) end },
    { "duplicate", function(p) create({ name = "straight-rail", position = p, direction = 4 }); return can("straight-rail", p, 4) end },
    { "parallel +2", function(p) create({ name = "straight-rail", position = p, direction = 4 }); return can("straight-rail", { p[1], p[2] + 2 }, 4) end },
    { "parallel +4", function(p) create({ name = "straight-rail", position = p, direction = 4 }); return can("straight-rail", { p[1], p[2] + 4 }, 4) end },
    { "next along", function(p) create({ name = "straight-rail", position = p, direction = 4 }); return can("straight-rail", { p[1] + 2, p[2] }, 4) end },
    { "diagonal crossing", function(p) create({ name = "straight-rail", position = p, direction = 4 }); return can("straight-rail", { p[1] - 1, p[2] - 1 }, 2) end },
    { "curve over straight", function(p) create({ name = "straight-rail", position = p, direction = 4 }); return can("curved-rail-a", { p[1], p[2] - 1 }, 4) end },
    { "elevated over ground", function(p) create({ name = "straight-rail", position = p, direction = 4 }); return can("elevated-straight-rail", p, 4) end },
    { "ground under elevated", function(p) create({ name = "elevated-straight-rail", position = p, direction = 4 }); return can("straight-rail", p, 4) end },
    { "elevated crossing ground", function(p) create({ name = "straight-rail", position = p, direction = 4 }); return can("elevated-straight-rail", p, 0) end },
    { "signal on crossing", function(p)
      local a = create({ name = "straight-rail", position = p, direction = 4 }); create({ name = "straight-rail", position = p, direction = 0 })
      local l = a.get_rail_end(defines.rail_direction.front).in_signal_location
      return l and can("rail-signal", l.position, l.direction) or { none = true } end },
    { "gate across straight", function(p) create({ name = "straight-rail", position = p, direction = 0 }); return can("gate", { p[1] + 0.5, p[2] + 0.5 }, 4) end },
    { "gate along straight", function(p) create({ name = "straight-rail", position = p, direction = 0 }); return can("gate", { p[1] + 0.5, p[2] + 0.5 }, 0) end },
    { "gate on curve", function(p) create({ name = "curved-rail-a", position = { p[1], p[2] - 1 }, direction = 0 }); return can("gate", { p[1] + 0.5, p[2] + 0.5 }, 4) end },
    { "chest on rail", function(p) create({ name = "straight-rail", position = p, direction = 4 }); return can("wooden-chest", { p[1] + 0.5, p[2] + 0.5 }, 0) end },
    { "pole beside rail", function(p) create({ name = "straight-rail", position = p, direction = 4 }); return can("small-electric-pole", { p[1] + 0.5, p[2] + 1.5 }, 0) end },
  }
  for i, c in ipairs(cases) do
    local ok, r = pcall(c[2], cell(i - 1))
    log("OVL " .. json({ case = c[1], at = cell(i - 1), answer = ok and r or nil, error = (not ok) and tostring(r) or nil }))
  end
  -- A gate actually built across track, for the screenshot.
  try("gate across track", function()
    create({ name = "straight-rail", position = { 101, 251 }, direction = 0 })
    create({ name = "straight-rail", position = { 101, 253 }, direction = 0 })
    for dx = -2, 1 do create({ name = "gate", position = { 101 + dx + 0.5, 251.5 }, direction = 4 }) end
  end)
end

local function stops()
  -- Item 10: every spot around a straight, diagonal, half-diagonal and elevated piece where a stop fits.
  local pieces = {
    { "straight-rail", 4, { 141, 221 } }, { "straight-rail", 2, { 160, 220 } },
    { "half-diagonal-rail", 2, { 181, 221 } }, { "elevated-straight-rail", 4, { 201, 241 } },
  }
  for _, p in ipairs(pieces) do
    try("stops " .. p[1], function()
      local rail = create({ name = p[1], position = p[3], direction = p[2] })
      local fits = {}
      for dx = -4, 4 do for dy = -4, 4 do
        for _, dir in ipairs({ 0, 2, 4, 6, 8, 10, 12, 14 }) do
          local pos = { rail.position.x + dx, rail.position.y + dy }
          if surface.can_place_entity({ name = "train-stop", position = pos, direction = dir, force = "player",
              build_check_type = defines.build_check_type.manual }) then
            fits[#fits + 1] = { dx = dx, dy = dy, direction = dir }
          end
        end
      end end
      log("STOP " .. json({ rail = p[1], direction = p[2], position = { x = rail.position.x, y = rail.position.y }, fits = fits }))
      rail.destroy()
    end)
  end
end

local function supports()
  -- Item 11: elevated track built piece by piece from a ramp, from a support, and round a curve from a support;
  -- each next piece checked with can_place_entity before it is built. Logs where the first refusal comes.
  local function from(label, first, kinds)
    local chain = start_chain(first, 1, 0)
    local start = first.position
    local along = 0
    for i, kind in ipairs(kinds) do
      local re = chain.re
      local here = re.location.position
      local pick
      for _, x in ipairs(re.get_rail_extensions("rail")) do
        if x.goal.rail_layer == ELEVATED then
          local ok = (kind == "straight" and STRAIGHTS[x.name]) or (kind == "left" and CURVES[x.name])
          if ok then
            local gx, gy = x.goal.position.x - here.x, x.goal.position.y - here.y
            local hx, hy = here.x - chain.prev.x, here.y - chain.prev.y
            if hx * gx + hy * gy > 0 and (kind ~= "left" or hx * gy - hy * gx < 0) then
              if not pick or (kind == "straight" and math.abs(hx * gy - hy * gx) < math.abs(hx * (pick.goal.position.y - here.y) - hy * (pick.goal.position.x - here.x))) then pick = x end
            end
          end
        end
      end
      if not pick then log("SUP " .. json({ case = label, piece = i, error = "no extension" })); return end
      local a = can(pick.name, pick.position, pick.direction)
      local dx, dy = pick.position.x - start.x, pick.position.y - start.y
      log("SUP " .. json({ case = label, piece = i, name = pick.name, position = pick.position, answer = a,
        along = along, straight_line = math.sqrt(dx * dx + dy * dy) }))
      local rail = create({ name = pick.name, position = pick.position, direction = pick.direction })
      along = along + (rail.rail_length or 0)
      chain.prev = { x = here.x, y = here.y }
      chain.re = end_at(rail, pick.goal.position)
      chain.rails[#chain.rails + 1] = rail
    end
  end
  local straight20 = {}
  for i = 1, 20 do straight20[i] = "straight" end
  try("supports from ramp", function()
    local ramp = create({ name = "rail-ramp", position = { 20, 341 }, direction = 4 })
    from("from ramp", ramp, straight20)
  end)
  try("supports from support", function()
    local first = create({ name = "elevated-straight-rail", position = { 21, 371 }, direction = 4 })
    local ok, s = pcall(create, { name = "rail-support", position = { 21, 371 }, direction = 4 })
    log("SUP " .. json({ case = "support under first piece", placed = ok and { x = s.position.x, y = s.position.y, direction = s.direction } or tostring(s) }))
    from("from support", first, straight20)
  end)
  try("supports round a curve", function()
    local first = create({ name = "elevated-straight-rail", position = { 121, 401 }, direction = 4 })
    pcall(create, { name = "rail-support", position = { 121, 401 }, direction = 4 })
    local kinds = { "straight", "left", "left", "left", "left", "straight", "straight", "straight", "straight", "straight", "straight", "straight" }
    from("curve from support", first, kinds)
  end)
  -- Where a support may stand under existing elevated track: every tile along the elevated run.
  try("support spots", function()
    if not elev_chain then return end
    local fits = {}
    for _, r in ipairs(elev_chain.rails) do
      for dx = -1, 1 do for dy = -1, 1 do
        for _, dir in ipairs({ 0, 2, 4, 6, 8, 10, 12, 14 }) do
          local pos = { r.position.x + dx, r.position.y + dy }
          if surface.can_place_entity({ name = "rail-support", position = pos, direction = dir, force = "player",
              build_check_type = defines.build_check_type.manual }) then
            fits[#fits + 1] = { rail = r.name, rail_position = { x = r.position.x, y = r.position.y }, rail_direction = r.direction, dx = dx, dy = dy, direction = dir }
          end
        end
      end end
    end
    log("SUP " .. json({ case = "support spots on the elevated run", fits = fits }))
  end)
end

local LEGACY = "0eNqN0OEKgjAQB/BXkfu8pM2s6atExLTDBnPKNiWRvXtTIZIM/DLY3f1/BzdCoTpsjdQO8hGkwxryrxoBJQpUoaawEuUQ0ZhGRkhlQwu1k06ihfw6Lp/hrru6QAM5JaBFjSFoXZivnu4wxUKqbWxINXra95oHh/B6Ag9psFw6zJMfke0Vk71islfMZjFbi3RDPH3EsjM9Pv54fPbY2jtueOnHm6CDlZUWWzeM00WM07V59jcCPRq73IDT0yVjF875OaPM+zfF2KgB"

local function legacy()
  -- Item 12: a 1.1 blueprint (straight, diagonal and curved rails and a signal, 8-way directions, version 1.1.110).
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  local r = stack.import_stack(LEGACY)
  local ents = stack.is_blueprint_setup() and stack.get_blueprint_entities() or {}
  log("LEG " .. json({ import_result = r, entities = ents }))
  log("BP legacy-reexport " .. stack.export_stack())
  try("legacy build", function()
    stack.build_blueprint({ surface = surface, force = "player", position = { 461, 301 }, build_mode = defines.build_mode.forced })
    export("legacy-built", { { 440, 280 }, { 490, 330 } })
  end)
end

-- ---- Phases ----

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 250, 230 }, 11)
  surface.force_generate_chunk_requests()
  local box = { { -20, -20 }, { 520, 480 } }
  for _, e in pairs(surface.find_entities(box)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = box })
  local tiles = {}
  for x = -20, 519 do for y = -20, 479 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
  surface.always_day = true
end

local SHOTS = {
  { "geo-ground.png", "every ground piece in every direction (open ends show endings)", { 64, 32 }, 1, { 3840, 2160 } },
  { "geo-elevated.png", "every elevated piece in every direction", { 64, 88 }, 1, { 3840, 2160 } },
  { "geo-ramps.png", "the ramp in its four directions", { 48, 136 }, 1, { 3840, 2160 } },
  { "long-straight.png", "30 straight pieces: variations; signals; a stop", { 30, 151 }, 1.5, { 3840, 1080 } },
  { "curves.png", "a curve run and the two lane changes: variations, curve signals", { 60, 175 }, 1, { 3840, 2160 } },
  { "diagonal.png", "a diagonal run with signals and a locomotive", { 175, 165 }, 1, { 3840, 2160 } },
  { "elevated-run.png", "elevated track with signals", { 330, 295 }, 1, { 3840, 2160 } },
  { "loop-train.png", "the loop with the train standing", { 255, 168 }, 0.8, { 3840, 2160 } },
  { "ramp-train.png", "a ramp with a wagon on it", { 160, 261 }, 1.5, { 3840, 2160 } },
  { "ghosts.png", "ghost rails, signal and stop", { 460, 155 }, 2, { 1920, 1080 } },
  { "gates.png", "gates across track; overlap cases", { 48, 232 }, 1, { 3840, 2160 } },
  { "supports.png", "supports: from a ramp, from a support, round a curve", { 70, 380 }, 0.75, { 3840, 2160 } },
  { "round-trips.png", "the train blueprint pasted, turned east and flipped (ghosts)", { 310, 430 }, 0.5, { 3840, 2160 } },
  { "legacy.png", "the 1.1 blueprint built", { 465, 305 }, 2, { 1920, 1080 } },
  { "stop-close.png", "the train stop close up (layers)", { 39, 152 }, 3, { 1920, 1080 } },
  { "signals-close.png", "signals close up on straight track", { 11, 151 }, 3, { 1920, 1080 } },
}

local windows = {}
local win_i, win_phase = 1, 0
local drive_tick, drive_until, curve_exported = nil, nil, false

local function windows_step()
  local e = windows[win_i]
  if not e then return true end
  if win_phase == 0 then
    if e.valid then player.opened = e end
  elseif win_phase == 2 then
    if player.opened then
      game.take_screenshot({ player = player, show_gui = true, path = OUT .. "window-" .. win_i .. "-" .. e.name .. ".png", anti_alias = true })
      log("SHOT window-" .. win_i .. "-" .. e.name .. ".png the " .. e.name .. "'s window")
    else note(e.name .. ": its window didn't open") end
  elseif win_phase == 4 then
    player.opened = nil
    win_i, win_phase = win_i + 1, -1
  end
  win_phase = win_phase + 1
  return false
end

local function drive_step(tick)
  local loco = train_parts[1]
  if not (loco and loco.valid and loco.train) then return true end
  local train = loco.train
  train.manual_mode = true
  train.speed = 0.15
  if (tick - drive_tick) % 2 == 0 then
    for i, e in ipairs(train_parts) do
      if e.valid then
        log("DRV " .. json({ t = tick - drive_tick, i = i, name = e.name, x = e.position.x, y = e.position.y, o = e.orientation }))
      end
    end
  end
  if not curve_exported and loco.orientation > 0.1 and loco.orientation < 0.15 then
    curve_exported = true
    export("train-curve", loop_box)
  end
  return tick >= drive_until
end

script.on_event(defines.events.on_tick, function(event)
  local t = event.tick
  if t == 30 then
    player = game.players[1]
    GROUND, ELEVATED = defines.rail_layer.ground, defines.rail_layer.elevated
    game.forces.player.research_all_technologies()
    scratch = game.create_inventory(1)
    try("god", function() player.set_controller({ type = defines.controllers.god }) end)
    try("prepare", prepare)
  elseif t == 60 then
    try("geometry", geometry)
    try("runs", runs)
    try("signals", signals_and_stop)
    try("overlaps", overlaps)
    try("stops", stops)
    try("supports", supports)
    try("legacy", legacy)
    flush()
  elseif t == 62 then
    try("snapping", snapping)
    try("loop", loop_and_train)
    flush()
  elseif t == 64 then
    local text
    for _, l in ipairs(lines) do
      local s = l:match("^BP train%-straight (.+)$")
      if s then text = s end
    end
    try("round trip", round_trip, text)
    flush()
  elseif t == 70 then
    player.teleport({ 255, 168 })
    for _, s in ipairs(SHOTS) do shot(s[1], s[2], { position = s[3], zoom = s[4], resolution = s[5] }) end
    -- The rail block colours with a signal in hand (whether a screenshot shows them is itself a result).
    try("block view", function()
      player.cursor_stack.set_stack({ name = "rail-signal", count = 10 })
      player.teleport({ 30, 151 })
    end)
  elseif t == 74 then
    try("block view shot", function()
      game.take_screenshot({ player = player, show_gui = true, position = { 30, 165 }, zoom = 1, resolution = { 3840, 2160 },
        path = OUT .. "block-view.png", anti_alias = true })
      log("SHOT block-view.png a signal in hand over the straight and curve runs")
    end)
    player.clear_cursor()
    for _, e in ipairs(train_parts) do windows[#windows + 1] = e end
    player.teleport({ 255, 168 })
    flush()
  elseif t > 80 and not drive_tick then
    if windows_step() then drive_tick = t; drive_until = t + 2400 end
  elseif drive_tick then
    local ok, finished = pcall(drive_step, t)
    if not ok then log("ERR drive " .. tostring(finished)) end
    if not ok or finished then
      flush()
      helpers.write_file(OUT .. "done.txt", "done\n", false)
      script.on_event(defines.events.on_tick, nil)
    end
  end
end)
