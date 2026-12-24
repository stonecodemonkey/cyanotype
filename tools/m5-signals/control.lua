-- Blueprint Designer, M5 signals and stops session (development use only): docs/m5-plan.md §6 C8. Run as a
-- scenario (see run.ps1). Sets up a sandbox for the stage C session:
--   * everything researched, a character in power armour, infinity chests of signals, stops, rail, gates and
--     rolling stock, the session's blueprints in the character's inventory, no enemies, no fog of war;
--   * the user's cases in rows on lab tiles (west), each with its track, markers and a label saying what to do. The
--     user does each case and saves the whole area as one blueprint in the game's library; the designer imports it;
--   * by script, far to the east (outside the user's area), the measured items, written to
--     script-output/bpd-m5-signals/results.txt with their screenshots:
--       CELL   item 1: a rail signal on every spot of every ground piece, its front extended left, straight or right
--       STATE  item 1: each scripted signal's state; colour layouts for both kinds; ghosts
--       ALT    item 2: can_place_entity at the alternative spots, alone and with the end's other spots taken
--       ALONE, CLOSE  item 4: every spot of a test layout alone, and with a signal on each spot nearby
--       STOPFIT       item 9: where a stop fits beside the same layout
--       SHOT   items 10 and 11: gates across track, a locomotive at a stop
--       BP, STOP      item 14: blueprints with a stop with no station and with station "", built and exported
--       BP, COPY      item 15: wired signals fast-replaced across kinds, and copy_settings between kinds
--       THRU          item 16: can_place_entity for rail laid through a signal
--       RAIL, BLOCK, SEG  item 13: the user's block layout, rails grouped by block and by segment
-- every4a.lua, written by run.ps1, holds the user's "01 Every 4a type, wired" string (item 6).

local OUT = "bpd-m5-signals/"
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

local ok_every, EVERY4A = pcall(require, "every4a")
if not ok_every then EVERY4A = nil end

local function create(spec)
  spec.force = spec.force or "player"
  local e = surface.create_entity(spec)
  if not e then error("could not create " .. spec.name .. " at " .. spec.position[1] .. "," .. spec.position[2]) end
  return e
end

local function pos(p) return { x = p.x, y = p.y } end

-- ---- Labels and markers ----

local WHITE, BLUE, GOLD, RED = { 1, 1, 1 }, { 0.8, 0.9, 1 }, { 1, 0.8, 0.1 }, { 1, 0.3, 0.3 }

local function text(t, p, color, scale, align)
  rendering.draw_text({ text = t, surface = surface, target = p, color = color or WHITE, scale = scale or 1.2,
    alignment = align or "left" })
end

local function label(x, y, title, steps)
  text(title, { x, y - 3.5 }, GOLD, 1.5)
  for i, s in ipairs(steps) do text(s, { x, y - 3.5 + i * 1.1 }, BLUE, 1.1) end
end

-- A ring (and a name) on the ground at (x, y): no tiles, so the blueprint holds only what the user builds.
local function ring(x, y, name, color, radius)
  rendering.draw_circle({ color = color or GOLD, radius = radius or 0.35, width = 3, filled = false, target = { x, y },
    surface = surface })
  if name then text(name, { x, y + 0.6 }, color or GOLD, 0.9, "center") end
end

-- ---- Track ----

local function track(x0, x1, y) -- east-west, y odd, x0 and x1 odd
  local t = {}
  for x = x0, x1, 2 do t[#t + 1] = create({ name = "straight-rail", position = { x, y }, direction = 4 }) end
  return t
end
local function track_ns(x, y0, y1) -- north-south, x odd
  local t = {}
  for y = y0, y1, 2 do t[#t + 1] = create({ name = "straight-rail", position = { x, y }, direction = 0 }) end
  return t
end

local RAIL_TYPES = { "straight-rail", "half-diagonal-rail", "curved-rail-a", "curved-rail-b" }
local STRAIGHTS = { ["straight-rail"] = true, ["half-diagonal-rail"] = true }
local CURVES = { ["curved-rail-a"] = true, ["curved-rail-b"] = true }
local FRONT, BACK = defines.rail_direction.front, defines.rail_direction.back

local function close(a, b) return math.abs(a.x - b.x) < 0.01 and math.abs(a.y - b.y) < 0.01 end
local function end_at(rail, p)
  for _, d in ipairs({ FRONT, BACK }) do
    local re = rail.get_rail_end(d)
    if close(re.location.position, p) then return re, d end
  end
end
local function heading(dir16)
  local a = dir16 * math.pi / 8
  return math.sin(a), -math.cos(a)
end

-- The piece that extends a rail end (re) left, straight or right, made if not there; and its end at the joint.
local function extension(re, kind)
  local here = re.location.position
  local hx, hy = heading(re.location.direction)
  local best, bestscore
  for _, x in ipairs(re.get_rail_extensions("rail")) do
    if x.goal.rail_layer == defines.rail_layer.ground then
      local gx, gy = x.goal.position.x - here.x, x.goal.position.y - here.y
      local cross = hx * gy - hy * gx -- y down: negative turns left
      local fits = (kind == "straight" and STRAIGHTS[x.name]) or (kind == "left" and CURVES[x.name] and cross < 0)
        or (kind == "right" and CURVES[x.name] and cross > 0)
      if fits then
        local score = kind == "straight" and math.abs(cross) / (math.sqrt(gx * gx + gy * gy) + 0.001) or 0
        if not bestscore or score < bestscore then best, bestscore = x, score end
      end
    end
  end
  if not best then error("no " .. kind .. " extension from " .. here.x .. "," .. here.y) end
  local rail = surface.find_entity(best.name, best.position)
    or create({ name = best.name, position = best.position, direction = best.direction })
  local joint = end_at(rail, here)
  local far = end_at(rail, best.goal.position)
  return rail, joint, far
end

-- A run from a rail's end: kinds is a list like { "straight", "straight", "right" }.
local function run_from(re, kinds)
  local rails = {}
  for _, k in ipairs(kinds) do
    local rail, _, far = extension(re, k)
    rails[#rails + 1] = rail
    re = far
  end
  return rails, re
end
local function rep(kind, n) local t = {} for i = 1, n do t[i] = kind end return t end

local SPOTS = { "in_signal_location", "out_signal_location", "alternative_in_signal_location", "alternative_out_signal_location" }
local function spots_of(re)
  local t = {}
  for _, k in ipairs(SPOTS) do
    local l = re[k]
    if l then t[#t + 1] = { kind = k, position = pos(l.position), direction = l.direction } end
  end
  return t
end

local function rail_data(r) return { name = r.name, position = pos(r.position), direction = r.direction } end

local function can(name, p, dir)
  local spec = { name = name, position = p, direction = dir or 0, force = "player" }
  spec.build_check_type = defines.build_check_type.manual
  local m = surface.can_place_entity(spec)
  spec.build_check_type = defines.build_check_type.blueprint_ghost
  local g = surface.can_place_entity(spec)
  return { manual = m, ghost = g }
end

local function signal_at(name, s)
  local ok, e = pcall(create, { name = name, position = { s.position.x, s.position.y }, direction = s.direction })
  return ok and e or nil, (not ok) and tostring(e) or nil
end

local function state_of(e)
  local st = { name = e.name, position = pos(e.position), direction = e.direction }
  pcall(function() st.signal_state = e.signal_state end)
  pcall(function() st.chain_signal_state = e.chain_signal_state end)
  return st
end

local shots = {}
local function queue_shot(file, what, p, zoom, res)
  shots[#shots + 1] = { file = file, what = what, position = p, zoom = zoom, resolution = res }
end

local function export(case, area)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = area, include_trains = true,
    include_station_names = true })
  local ok, s = pcall(stack.export_stack)
  log("BP " .. case .. " " .. (ok and s or ("failed: " .. tostring(s))))
  return ok and s or nil
end

-- ---- By script (east of x 400) ----

local SX = 400
local scripted_signals = {}

-- Item 1: the plate's slots. One cell per ground piece, direction and front extension (left, straight, right),
-- with a rail signal on every spot of the piece's two ends and of the extension's end at the joint.
local PIECES = {
  { "straight-rail", { 0, 2, 4, 6 } }, { "half-diagonal-rail", { 0, 2, 4, 6 } },
  { "curved-rail-a", { 0, 2, 4, 6, 8, 10, 12, 14 } }, { "curved-rail-b", { 0, 2, 4, 6, 8, 10, 12, 14 } },
}
local function cells()
  local i = 0
  for _, pc in ipairs(PIECES) do
    for _, dir in ipairs(pc[2]) do
      for _, kind in ipairs({ "left", "straight", "right" }) do
        local col, row = i % 8, math.floor(i / 8)
        local cx, cy = SX + col * 16, row * 16
        local cell = { i = i, piece = pc[1], direction = dir, kind = kind, signals = {} }
        try("cell " .. i, function()
          local base = create({ name = pc[1], position = { cx, cy }, direction = dir })
          cell.base = rail_data(base)
          local front, back = base.get_rail_end(FRONT), base.get_rail_end(BACK)
          local ext, joint = extension(front, kind)
          cell.extension = rail_data(ext)
          local function fill(re, which)
            for _, s in ipairs(spots_of(re)) do
              local e, err = signal_at("rail-signal", s)
              s["end"] = which
              s.created = e ~= nil
              if err then s.error = err end
              if e then scripted_signals[#scripted_signals + 1] = e; s.created_at = pos(e.position) end
              cell.signals[#cell.signals + 1] = s
            end
          end
          fill(front, "base-front"); fill(back, "base-back"); fill(joint, "extension-joint")
          cell.shot = "cell-" .. i .. ".png"
          queue_shot(cell.shot, "item 1 cell " .. i, { base.position.x, base.position.y }, 2, { 1024, 1024 })
        end)
        log("CELL " .. json(cell))
        i = i + 1
      end
    end
  end
end

-- Item 1: what each kind shows on empty track, in four layouts, and as ghosts.
local function colour_layouts()
  local y0 = 161
  for k, kind in ipairs({ "rail-signal", "rail-chain-signal" }) do
    local x0 = SX + 1 + (k - 1) * 70
    local function spot(rail, d, which) return spots_of(rail.get_rail_end(d))[which] end
    local function put(s, case)
      local e, err = signal_at(kind, s)
      if e then scripted_signals[#scripted_signals + 1] = e
      else log("ERR colour " .. kind .. " " .. case .. " " .. tostring(err)) end
    end
    -- a: two signals the same way on a long straight (each block has an exit)
    local a = track(x0, x0 + 40, y0)
    put(spot(a[5], FRONT, 1), "a1"); put(spot(a[15], FRONT, 1), "a2")
    -- b: a signal into a dead-end stub
    local b = track(x0, x0 + 16, y0 + 20)
    put(spot(b[4], FRONT, 1), "b")
    -- c: a lone signal
    local c = track(x0, x0 + 40, y0 + 40)
    put(spot(c[10], FRONT, 1), "c")
    -- d: two signals facing each other
    local d = track(x0, x0 + 40, y0 + 60)
    put(spot(d[8], FRONT, 1), "d1"); put(spot(d[12], FRONT, 2), "d2")
    -- e: ghosts on a straight
    local e = track(x0, x0 + 20, y0 + 80)
    for j, piece in ipairs({ e[3], e[8] }) do
      local s = spot(piece, FRONT, j)
      try("ghost " .. kind, create, { name = "entity-ghost", inner_name = kind, position = { s.position.x, s.position.y },
        direction = s.direction })
    end
    for n, yy in ipairs({ y0, y0 + 20, y0 + 40, y0 + 60, y0 + 80 }) do
      local case = ({ "a", "b", "c", "d", "e" })[n]
      queue_shot("colour-" .. kind .. "-" .. case .. ".png", "item 1 " .. kind .. " layout " .. case,
        { x0 + 20, yy }, 1.5, { 2560, 640 })
    end
  end
end

-- Item 2: the alternative spots, by can_place_entity: alone, and with the same end's in and out spots taken.
local function alternatives()
  local i = 0
  for _, pc in ipairs(PIECES) do
    if pc[1] ~= "straight-rail" then
      for _, dir in ipairs(pc[2]) do
        local cx, cy = SX + 150 + (i % 10) * 12, 400 + math.floor(i / 10) * 12
        try("alt " .. i, function()
          local base = create({ name = pc[1], position = { cx, cy }, direction = dir })
          for _, d in ipairs({ FRONT, BACK }) do
            local sp = spots_of(base.get_rail_end(d))
            for _, s in ipairs(sp) do
              if s.kind:find("alternative") then
                local alone = can("rail-signal", s.position, s.direction)
                local taken = {}
                for _, t in ipairs(sp) do
                  if not t.kind:find("alternative") then
                    local e = signal_at("rail-signal", t)
                    if e then
                      taken[#taken + 1] = { kind = t.kind, answer = can("rail-signal", s.position, s.direction) }
                      e.destroy()
                    end
                  end
                end
                log("ALT " .. json({ piece = rail_data(base), ["end"] = (d == FRONT) and "front" or "back", spot = s,
                  alone = alone, with = taken }))
              end
            end
          end
        end)
        i = i + 1
      end
    end
  end
end

-- Items 4, 9 and 16: a test layout: an east-west run with a switch (a left branch), a north-south run crossing it,
-- and an open end.
local layout_rails = {}
local function test_layout()
  local x0, y0 = SX + 151, 21
  local ew = track(x0, x0 + 40, y0)
  for _, r in ipairs(ew) do layout_rails[#layout_rails + 1] = r end
  local branch = run_from(ew[6].get_rail_end(FRONT), { "left", "left", "straight", "straight" })
  for _, r in ipairs(branch) do layout_rails[#layout_rails + 1] = r end
  local ns = track_ns(x0 + 24, y0 - 12, y0 + 12)
  for _, r in ipairs(ns) do layout_rails[#layout_rails + 1] = r end
  log("NOTE layout " .. json({ ew = #ew, branch = #branch, ns = #ns, at = { x0, y0 } }))
end

local function spot_tests()
  local seen, all = {}, {}
  for _, r in ipairs(layout_rails) do
    for _, d in ipairs({ FRONT, BACK }) do
      for _, s in ipairs(spots_of(r.get_rail_end(d))) do
        local key = s.position.x .. "," .. s.position.y .. "," .. s.direction
        if not seen[key] then
          seen[key] = true
          s.rail = rail_data(r)
          all[#all + 1] = s
        end
      end
    end
  end
  for _, s in ipairs(all) do
    log("ALONE " .. json({ spot = s, answer = can("rail-signal", s.position, s.direction) }))
  end
  for _, s in ipairs(all) do
    for _, t in ipairs(all) do
      local dx, dy = t.position.x - s.position.x, t.position.y - s.position.y
      local dist = math.sqrt(dx * dx + dy * dy)
      if t ~= s and dist <= 4.5 then
        local e = signal_at("rail-signal", t)
        if e then
          log("CLOSE " .. json({ spot = { position = s.position, direction = s.direction, kind = s.kind },
            other = { position = t.position, direction = t.direction, kind = t.kind }, dist = dist,
            answer = can("rail-signal", s.position, s.direction) }))
          e.destroy()
        end
      end
    end
  end
end

local function stop_tests()
  local function fits_for(r)
    local f = {}
    for dx = -3, 3 do
      for dy = -3, 3 do
        for _, dir in ipairs({ 0, 4, 8, 12 }) do
          local p = { r.position.x + dx, r.position.y + dy }
          local a = can("train-stop", p, dir)
          if a.manual or a.ghost then f[#f + 1] = { dx = dx, dy = dy, direction = dir, manual = a.manual, ghost = a.ghost } end
        end
      end
    end
    return f
  end
  for _, r in ipairs(layout_rails) do
    if r.valid and r.name == "straight-rail" then log("STOPFIT " .. json({ rail = rail_data(r), fits = fits_for(r) })) end
  end
end

-- Item 16: rail laid through a signal (can_place_entity), by hand and as a ghost.
local function through()
  local y = 281
  local t = track(SX + 151, SX + 171, y)
  local s = spots_of(t[6].get_rail_end(FRONT))[1]
  local e = signal_at("rail-signal", s)
  log("NOTE 16 signal " .. json({ spot = s, created = e ~= nil }))
  for _, x in ipairs({ s.position.x - 1.5, s.position.x - 0.5, s.position.x + 0.5, s.position.x + 1.5 }) do
    for _, yy in ipairs({ y - 4, y - 2 }) do
      local p = { x, yy }
      log("THRU " .. json({ rail = "straight-rail", position = p, direction = 0, answer = can("straight-rail", p, 0) }))
    end
  end
end

-- Item 10: gates across east-west and north-south track, close up.
local function gates()
  local y = 121
  track(SX + 151, SX + 171, y)
  for dy = -3, 2 do try("gate ew", create, { name = "gate", position = { SX + 161.5, y + dy + 0.5 }, direction = 0 }) end
  queue_shot("gates-ew.png", "item 10 gates across east-west track", { SX + 161.5, y }, 3, { 1280, 1024 })
  local x = SX + 191
  track_ns(x, 111, 131)
  for dx = -3, 2 do try("gate ns", create, { name = "gate", position = { x + dx + 0.5, 121.5 }, direction = 4 }) end
  queue_shot("gates-ns.png", "item 10 gates across north-south track", { x, 121.5 }, 3, { 1280, 1024 })
end

-- Item 11: a locomotive at a stop, close up (the overlay's layer against vehicles).
local function loco_at_stop()
  local y = 241
  track(SX + 151, SX + 191, y)
  local st = create({ name = "train-stop", position = { SX + 171, y + 2 }, direction = 4 })
  st.backer_name = "Overlay check"
  local l = create({ name = "locomotive", position = { SX + 168, y }, orientation = 0.25 })
  log("NOTE 11 locomotive " .. json({ stop = pos(st.position), locomotive = pos(l.position), orientation = l.orientation }))
  queue_shot("loco-at-stop.png", "item 11 a locomotive at a stop", { SX + 170, y + 1 }, 3, { 1280, 1024 })
end

-- Item 14: blueprints holding a stop with no station and with station "", built, revived and exported.
local function station_names()
  local y = 321
  track(SX + 151, SX + 211, y)
  for k, case in ipairs({ "none", "empty" }) do
    try("14 " .. case, function()
      local ent = { entity_number = 1, name = "train-stop", position = { 1, 1 }, direction = 4 }
      if case == "empty" then ent.station = "" end
      local stack = scratch[1]
      stack.set_stack({ name = "blueprint" })
      stack.set_blueprint_entities({ ent })
      log("BP 14-" .. case .. "-written " .. stack.export_stack())
      local at = { SX + 161 + (k - 1) * 30, y + 2 }
      local ghosts = stack.build_blueprint({ surface = surface, force = "player", position = at,
        build_mode = defines.build_mode.forced })
      for _, g in ipairs(ghosts or {}) do
        local _, e = g.revive()
        if e then log("STOP " .. json({ case = case, asked = at, position = pos(e.position), direction = e.direction,
          backer_name = e.backer_name })) end
      end
      if not ghosts or #ghosts == 0 then note("14 " .. case .. ": no ghost built at " .. json(at)) end
      export("14-" .. case .. "-built", { { at[1] - 6, y - 4 }, { at[1] + 6, y + 6 } })
    end)
  end
end

-- Item 15: wired signals fast-replaced across kinds, and copy_settings between and across kinds.
local function settings_tests()
  local y = 361
  local t = track(SX + 151, SX + 251, y)
  local function at(n) return spots_of(t[n].get_rail_end(FRONT))[1] end
  local function wire_and_set(e, blue)
    local cc = create({ name = "constant-combinator", position = { e.position.x, e.position.y - 3 } })
    e.get_wire_connector(defines.wire_connector_id.circuit_red, true)
      .connect_to(cc.get_wire_connector(defines.wire_connector_id.circuit_red, true))
    local cb = e.get_or_create_control_behavior()
    pcall(function() cb.close_signal = true end)
    pcall(function() cb.read_signal = true end)
    pcall(function() cb.circuit_condition = { first_signal = { type = "virtual", name = "signal-A" }, comparator = ">", constant = 5 } end)
    pcall(function() cb.red_signal = { type = "virtual", name = "signal-R" } end)
    pcall(function() cb.green_signal = { type = "virtual", name = "signal-G" } end)
    if blue then pcall(function() cb.blue_signal = { type = "virtual", name = "signal-B" } end) end
    return e
  end
  local function area_of(e) return { { e.position.x - 4, e.position.y - 5 }, { e.position.x + 4, e.position.y + 3 } } end
  -- fast replace: a wired rail signal by a chain signal, and a wired chain signal by a rail signal
  for n, pair in ipairs({ { "rail-signal", "rail-chain-signal", 3 }, { "rail-chain-signal", "rail-signal", 9 } }) do
    try("15 fast replace " .. n, function()
      local s = at(pair[3])
      local e = wire_and_set(create({ name = pair[1], position = { s.position.x, s.position.y }, direction = s.direction }), pair[1] == "rail-chain-signal")
      export("15-before-" .. pair[1], area_of(e))
      local r = surface.create_entity({ name = pair[2], position = { s.position.x, s.position.y }, direction = s.direction,
        force = "player", fast_replace = true, player = player, spill = false })
      log("NOTE 15 fast replace " .. pair[1] .. " -> " .. pair[2] .. ": " .. tostring(r and r.name))
      if r then export("15-after-" .. pair[1] .. "-to-" .. pair[2], area_of(r)) end
    end)
  end
  -- copy_settings: source (wired, set) onto an unset target, for each pair of kinds
  local k = 0
  for _, a in ipairs({ "rail-signal", "rail-chain-signal" }) do
    for _, b in ipairs({ "rail-signal", "rail-chain-signal" }) do
      try("15 copy " .. a .. " " .. b, function()
        local sa, sb = at(15 + k * 8), at(19 + k * 8)
        local src = wire_and_set(create({ name = a, position = { sa.position.x, sa.position.y }, direction = sa.direction }), a == "rail-chain-signal")
        local dst = create({ name = b, position = { sb.position.x, sb.position.y }, direction = sb.direction })
        local ok, err = pcall(function() dst.copy_settings(src, player) end)
        log("COPY " .. json({ from = a, to = b, ok = ok, err = (not ok) and tostring(err) or nil }))
        export("15-copy-" .. a .. "-to-" .. b, { { dst.position.x - 3, dst.position.y - 3 }, { dst.position.x + 3, dst.position.y + 3 } })
      end)
      k = k + 1
    end
  end
end

-- ---- The user's cases (west) ----

local X0, LABEL_X, ROW = 0, -60, 16
local row_y = 1
local function next_row(extra)
  local y = row_y
  row_y = row_y + ROW + (extra or 0)
  return y
end
local block_area

local function cases()
  -- Item 2: the alternative spots by hand.
  local y = next_row(14)
  label(LABEL_X, y, "Case 2: alternative spots (item 2)", {
    "On the curve, take a rail signal and put the cursor on each RED ring in turn, clicking once on each.",
    "Gold rings are the ordinary spots: leave them. Note whether a signal lands on each red ring, or elsewhere, or is refused." })
  try("2 curve", function()
    local start = create({ name = "straight-rail", position = { X0 + 1, y }, direction = 4 })
    local rails = run_from(start.get_rail_end(FRONT), { "straight", "straight", "right", "right", "right", "right", "straight", "straight" })
    for _, r in ipairs(rails) do
      if CURVES[r.name] then
        for _, d in ipairs({ FRONT, BACK }) do
          for _, s in ipairs(spots_of(r.get_rail_end(d))) do
            ring(s.position.x, s.position.y, nil, s.kind:find("alternative") and RED or GOLD, 0.3)
          end
        end
      end
    end
  end)
  row_y = row_y + 10

  -- Item 3: how near the cursor a signal and a stop snap.
  y = next_row()
  track(X0 + 1, X0 + 79, y)
  label(LABEL_X, y, "Case 3: snap reach (item 3)", {
    "3s: take a rail signal; for each ring north of the track, put the cursor on it and click (one click each).",
    "3t: take a train stop; for each ring south of the track, put the cursor on it and click.",
    "Rings are 0.5, 1, 2, 3 and 4 tiles beyond the spot. Note which are refused." })
  for k, d in ipairs({ 0.5, 1, 2, 3, 4 }) do
    ring(X0 + 2 + (k - 1) * 14 + 0.5, y - 1.5 - d, "3s " .. d)
    ring(X0 + 9 + (k - 1) * 14, y + 2 + d, "3t " .. d)
  end

  -- Item 5: R and a drag with a signal.
  y = next_row()
  track(X0 + 1, X0 + 79, y)
  label(LABEL_X, y, "Case 5: R and drag with a signal (item 5)", {
    "5a: take a rail signal, hover just north of the track near ring 5a, press R a few times. Note what changes. Click once.",
    "5b: hold the left button from ring 5b to ring 5b' (along the track, north side). Note what is placed." })
  ring(X0 + 10.5, y - 1.5, "5a"); ring(X0 + 30.5, y - 1.5, "5b"); ring(X0 + 70.5, y - 1.5, "5b'")

  -- Item 6: blueprints pasted with no track, beside a switch, and the Every 4a blueprint.
  y = next_row(6)
  label(LABEL_X, y, "Case 6: pasting (item 6). The three blueprints are in your inventory.", {
    "6a: paste 'Case 6a: signal and stop, no track' on ring 6a (bare ground). Note the messages.",
    "6b: paste 'Case 6b: a stop' so the stop sits on ring 6b, beside the switch. Note the message.",
    "6c: paste '01 Every 4a type, wired' so its train stop (at its east edge) sits on ring 6c, south of the track.",
    "    Note where the stop lands." })
  ring(X0 + 10, y + 4, "6a")
  try("6b switch", function()
    local t = track(X0 + 31, X0 + 59, y)
    run_from(t[6].get_rail_end(FRONT), { "right", "right" })
    ring(X0 + 43, y + 2, "6b")
  end)
  track(X0 + 71, X0 + 119, y + 10)
  ring(X0 + 101, y + 12, "6c")
  row_y = row_y + 6

  -- Items 7 and 8: a stop's name in alt mode; R with a stop.
  y = next_row()
  track(X0 + 1, X0 + 59, y)
  label(LABEL_X, y, "Cases 7 and 8: a stop (items 7, 8)", {
    "7: with alt mode on (Alt), screenshot the stop 'Alt mode name' close up. Save it into C:\\My\\factorio\\screenshots.",
    "8: take a train stop, hover south of the track near ring 8, press R a few times. Note what changes. Click once." })
  try("7 stop", function()
    local st = create({ name = "train-stop", position = { X0 + 11, y + 2 }, direction = 4 })
    st.backer_name = "Alt mode name"
  end)
  ring(X0 + 41, y + 2, "8")

  -- Items 11 and 12: a locomotive near a stop.
  y = next_row(4)
  label(LABEL_X, y, "Case 11: locomotive snap to a stop (items 11, 12)", {
    "11a to 11e: take a locomotive facing EAST (R until it does); click once on each ring. Each stop is east of its ring.",
    "11f: a locomotive facing WEST, click on ring 11f.   11g: facing EAST, click on ring 11g (a wagon stands west of it).",
    "12: a locomotive facing EAST, click on ring 12 (the stop is blue). Note anything the game says." })
  local stops = { { "11a", 1 }, { "11b", 2 }, { "11c", 3 }, { "11d", 3.5 }, { "11e", 4.5 }, { "11f", 0 }, { "11g", -0.4 }, { "12", 0 } }
  for k, c in ipairs(stops) do
    local yy = y + math.floor((k - 1) / 4) * 8
    local base = X0 + 1 + ((k - 1) % 4) * 40
    try(c[1], function()
      track(base, base + 34, yy)
      local stop_x = base + 26
      local st = create({ name = "train-stop", position = { stop_x, yy + 2 }, direction = 4 })
      st.backer_name = "Case " .. c[1]
      if c[1] == "12" then st.color = { r = 0.1, g = 0.3, b = 1 } end
      local sx = stop_x - 3 -- the snap spot: the locomotive's centre 3 tiles back, on the track
      if c[1] == "11g" then create({ name = "cargo-wagon", position = { sx - 7.8, yy }, orientation = 0.25 }) end
      local mx = (c[1] == "11g") and (sx + c[2]) or (sx - c[2])
      ring(mx, yy, c[1])
    end)
  end
  row_y = row_y + 8

  -- Item 13: block colours.
  y = next_row(20)
  label(LABEL_X, y, "Case 13: block colours (item 13)", {
    "13a: take a rail signal, hold the cursor over this layout, screenshot it (the coloured blocks show).",
    "13b: the same with a train stop in hand. Save both into C:\\My\\factorio\\screenshots." })
  try("13 layout", function()
    local t = track(X0 + 1, X0 + 61, y)
    run_from(t[8].get_rail_end(FRONT), { "left", "left", "straight", "straight", "straight" })
    track_ns(X0 + 41, y - 14, y + 14)
    for _, n in ipairs({ 4, 12, 24 }) do
      local s = spots_of(t[n].get_rail_end(FRONT))[1]
      signal_at("rail-signal", s)
    end
    local s2 = spots_of(t[18].get_rail_end(FRONT))[2]
    signal_at("rail-chain-signal", s2)
    create({ name = "train-stop", position = { X0 + 53, y + 2 }, direction = 4 })
    block_area = { { X0 - 2, y - 18 }, { X0 + 66, y + 16 } }
  end)
  row_y = row_y + 12

  -- Item 14: a stop and a signal placed by hand.
  y = next_row()
  track(X0 + 1, X0 + 41, y)
  label(LABEL_X, y, "Case 14: placing by hand (item 14)", {
    "Place a train stop on ring 14t and a rail signal on ring 14s. Leave them as the game names them." })
  ring(X0 + 11, y + 2, "14t"); ring(X0 + 30.5, y - 1.5, "14s")

  -- Item 16: track under signals and stops.
  y = next_row(4)
  label(LABEL_X, y, "Case 16: removing track under signals and stops (item 16)", {
    "16a: right button on the rail piece under ring 16a (a signal beside it). Note the message and what goes.",
    "16b: the same on the rail beside the stop, ring 16b.",
    "16c: the deconstruction planner, its filter set to Rail only, dragged over ring 16c's rails. Note what is marked.",
    "16d: Ctrl+Shift+click the blueprint 'Case 16d: north-south rail' so it runs through 16d's red ring (the signal).",
    "16e: lay north-south rail with the rail planner through ring 16e's signal. Note the messages." })
  local function case16(name, bx, yy, with_stop)
    local t = track(bx, bx + 20, yy)
    local s = spots_of(t[6].get_rail_end(FRONT))[1]
    if with_stop then
      create({ name = "train-stop", position = { t[6].position.x, yy + 2 }, direction = 4 })
      ring(t[6].position.x, yy, name)
    else
      signal_at("rail-signal", s)
      ring(t[6].position.x, yy, name)
    end
    return s
  end
  case16("16a", X0 + 1, y, false)
  case16("16b", X0 + 31, y, true)
  case16("16c", X0 + 61, y, false)
  local sd = case16("16d", X0 + 1, y + 12, false)
  local se = case16("16e", X0 + 31, y + 12, false)
  rendering.draw_circle({ color = RED, radius = 0.5, width = 3, filled = false, target = { sd.position.x, sd.position.y }, surface = surface })
  rendering.draw_circle({ color = RED, radius = 0.5, width = 3, filled = false, target = { se.position.x, se.position.y }, surface = surface })
  row_y = row_y + 14
  return row_y
end

-- The session's blueprints, made as strings and put in the character's inventory.
local function blueprint_string(entities, name)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.set_blueprint_entities(entities)
  stack.label = name
  return stack.export_stack()
end

local function give_blueprints()
  local main = player.get_main_inventory()
  local list = {
    { "Case 6a: signal and stop, no track", blueprint_string({
      { entity_number = 1, name = "rail-signal", position = { 0.5, -1.5 }, direction = 4 },
      { entity_number = 2, name = "train-stop", position = { 5, 3 }, direction = 4 } }, "Case 6a: signal and stop, no track") },
    { "Case 6b: a stop", blueprint_string({ { entity_number = 1, name = "train-stop", position = { 1, 1 }, direction = 4 } }, "Case 6b: a stop") },
    { "Case 16d: north-south rail", blueprint_string({
      { entity_number = 1, name = "straight-rail", position = { 1, -3 }, direction = 0 },
      { entity_number = 2, name = "straight-rail", position = { 1, -1 }, direction = 0 },
      { entity_number = 3, name = "straight-rail", position = { 1, 1 }, direction = 0 },
      { entity_number = 4, name = "straight-rail", position = { 1, 3 }, direction = 0 } }, "Case 16d: north-south rail") },
  }
  if EVERY4A then list[#list + 1] = { "01 Every 4a type, wired", EVERY4A } else note("6c: every4a.lua not found") end
  for _, b in ipairs(list) do
    local slot = main.find_empty_stack()
    if slot then
      slot.set_stack({ name = "blueprint" })
      local r = slot.import_stack(b[2])
      log("NOTE blueprint '" .. b[1] .. "' given: " .. (r == 0 and "yes" or ("import result " .. r)))
    else note("no empty slot for " .. b[1]) end
  end
end

-- Item 13: the block layout's rails, grouped by block and by segment.
local function blocks()
  if not block_area then return end
  local rails = surface.find_entities_filtered({ area = block_area, type = RAIL_TYPES })
  for i, r in ipairs(rails) do log("RAIL " .. json({ id = i, rail = rail_data(r) })) end
  local parent = {}
  for i = 1, #rails do parent[i] = i end
  local function find(i) while parent[i] ~= i do i = parent[i] end return i end
  for i = 1, #rails do
    for j = i + 1, #rails do
      local ok, same = pcall(function() return rails[i].is_rail_in_same_rail_block_as(rails[j]) end)
      if not ok then log("ERR block " .. tostring(same)); return end
      if same then parent[find(j)] = find(i) end
    end
  end
  local by = {}
  for i = 1, #rails do local g = find(i); by[g] = by[g] or {}; table.insert(by[g], i) end
  for _, ids in pairs(by) do log("BLOCK " .. json(ids)) end
  local function index(e) for k, r in ipairs(rails) do if r == e then return k end end return -1 end
  for i, r in ipairs(rails) do
    local ok, seg = pcall(function() return r.get_rail_segment_rails(FRONT) end)
    if ok then
      local ids = {}
      for _, s in ipairs(seg) do ids[#ids + 1] = index(s) end
      log("SEG " .. json({ id = i, rails = ids }))
    else log("ERR seg " .. tostring(seg)); return end
  end
end

-- ---- Setup ----

local STOCK = {
  "rail", "rail-signal", "rail-chain-signal", "train-stop", "gate", "stone-wall", "locomotive", "cargo-wagon",
  "rocket-fuel", "medium-electric-pole", "constant-combinator",
}

local function ground(left, top, right, bottom)
  surface.request_to_generate_chunks({ (left + right) / 2, (top + bottom) / 2 },
    math.ceil(math.max(right - left, bottom - top) / 64) + 1)
  surface.force_generate_chunk_requests()
  local area = { { left, top }, { right, bottom } }
  for _, e in pairs(surface.find_entities(area)) do
    if e.valid and e.type ~= "character" then e.destroy() end
  end
  surface.destroy_decoratives({ area = area })
  local tiles = {}
  for x = left, right - 1 do
    for y = top, bottom - 1 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end
  end
  surface.set_tiles(tiles)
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
    for _, n in ipairs({ "rail-signal", "rail-chain-signal", "train-stop", "locomotive" }) do main.insert({ name = n, count = 20 }) end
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
    try("no enemy bases", function()
      local mgs = surface.map_gen_settings
      if mgs.autoplace_controls and mgs.autoplace_controls["enemy-base"] then
        mgs.autoplace_controls["enemy-base"].size = 0
        surface.map_gen_settings = mgs
      end
    end)
    ground(-100, -30, 180, 260)
    ground(SX - 20, -20, SX + 300, 560)
    try("cells", cells)
    try("colour layouts", colour_layouts)
    try("alternatives", alternatives)
    try("layout", test_layout)
    try("gates", gates)
    try("loco at stop", loco_at_stop)
    try("through", through)
    flush()
  elseif t == 32 then
    try("spot tests", spot_tests)
    try("stop tests", stop_tests)
    try("station names", station_names)
    try("settings", settings_tests)
    flush()
  elseif t == 34 then
    try("cases", cases)
    for k, name in ipairs(STOCK) do
      try("chest " .. name, function()
        local chest = create({ name = "infinity-chest", position = { -40 + (k - 1) % 6 * 2, -20 + math.floor((k - 1) / 6) * 2 } })
        chest.set_infinity_container_filter(1, { name = name, count = prototypes.item[name].stack_size, mode = "exactly" })
      end)
    end
    text("Stock (always full)", { -35, -23 }, WHITE, 1.5, "center")
    try("kit", kit)
    try("blueprints", give_blueprints)
    try("clear enemies", function()
      for _, e in pairs(surface.find_entities_filtered({ force = "enemy" })) do e.destroy() end
      game.forces.enemy.kill_all_units()
    end)
    try("chart", function()
      game.forces.player.chart(surface, { { -160, -80 }, { SX + 340, 600 } })
      game.forces.player.chart_all(surface)
    end)
    flush()
  elseif t == 120 then
    -- Signal states and block groups once the rail network has settled; then the screenshots.
    for _, e in ipairs(scripted_signals) do if e.valid then log("STATE " .. json(state_of(e))) end end
    try("blocks", blocks)
    for _, s in ipairs(shots) do
      if try("shot " .. s.file, game.take_screenshot, { surface = surface, position = s.position, zoom = s.zoom,
        resolution = s.resolution, path = OUT .. s.file, anti_alias = true, show_entity_info = false }) then
        log("SHOT " .. s.file .. " " .. s.what)
      end
    end
    flush()
    helpers.write_file(OUT .. "done.txt", "done\n", false)
    game.print("Signals session ready. The cases run south from here, labels on the left. When done, save one " ..
      "blueprint of the whole area (x -100 to 180, y -30 to " .. row_y .. ") in your library, and close the game.")
  end
end)
