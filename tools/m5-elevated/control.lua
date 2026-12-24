-- Blueprint Designer, M5 stage D session: elevated rails (development use only; docs/m5-plan.md section 7, D7).
-- Run as a scenario through run.ps1 -Case NAME. case.lua, written by run.ps1, names the case. One question per
-- scenario. Everything is written under script-output/bpd-m5-elevated/:
--   <case>.txt        one record a line, by its first word (below)
--   <case>/*.png      screenshots (unattended cases), 1099 x 789 like tools/m5-check-c; zoom 1 (32 px a tile)
--                     except the reach overviews (zoom 0.5)
--   <case>/views.json each shot's centre, zoom and size; per layout the blueprint string, its entities in world
--                     coordinates and the offset from blueprint to world coordinates (world = blueprint + offset),
--                     so the designer can take matching shots
--   <case>.done       written last by the unattended cases; run.ps1 waits for it, then closes the game normally
--
-- Unattended cases (D7 items 1, 4, 5):
--   reach     support reach by can_place_entity (build_check_type manual; blueprint_ghost logged beside it).
--             Every piece between holder and tested piece is a real entity (create_entity). Joints are read from
--             the game itself: LuaEntity.get_rail_end(...).location is the joint (position, outward 16-way
--             direction, rail_layer), the positions RailTable.cs holds. Chains are grown with
--             LuaRailEnd.get_rail_extensions("rail"), as tools/m5-probe did. Supports stand on joints facing the
--             joint's direction mod 8, except in the off-joint cases. Two ways of testing a piece:
--               grow:   the next piece is tested, then built (as the probe did), stopping 3 refusals after the first;
--               retest: track is built whole, then each piece in turn is destroyed, tested and built again.
--             Lines: REACH {case, test, piece, name, position, direction, distances, manual, ghost}.
--             along_near / along_far / along_centre: along the track from the holder's joint (a ramp's: its
--             elevated end) to the piece's near end, far end and centre. "Centre" is always the midpoint along
--             the track (near + length / 2), never the entity's position. straight_near / straight_far: in a
--             straight line from the holder's own position to the piece's ends; straight_position: to the
--             entity's position (not its track midpoint, on curves).
--             PROTO: support_range, snap_to_spots_distance, build_grid_size as the running game has them;
--             SUPPORT: where each created support actually stands. The cases are the REACH table: edit it freely.
--             The ramp cases come last, after the support cases, in the same run.
--   pictures  each PICTURES layout built in its own cell and shot. SHOT lines, views.json.
--   trains    locomotive and wagon along ramps (up and down) and on elevated straight, diagonal and curve, shot
--             (the only source for drawing trains on elevated track); can_place_entity for a ground vehicle
--             under an elevated one (both orders), for two vehicles on one ramp, and on elevated straight track.
--             TRAIN lines with the vehicle's position, orientation and LuaEntity.draw_data (RollingStockDrawData:
--             position, orientation, slope, height). can_place_entity takes no rail layer and no orientation (only
--             direction), so the layer cases also try create_entity and record where the vehicle went.
--
-- Cases by the user (D7 items 2, 3, 6), as tools/m5-focus: a panel on the left says what the case tests, the
-- steps and what to expect; gold rings mark where to click; the player gets the items, with a long build reach.
--   EVENT    every on_built_entity (ghosts too), with the counts of rail, ramps and supports left
--   PRE      every on_pre_build (its position is where the player clicked; a build is credited to the ring
--            nearest that click). NOTHING: a pre-build with no build in its tick. The game raises no event for a
--            refused build; if it raises on_pre_build for one, NOTHING catches it, otherwise the panel's Refused
--            buttons do (with the message the user notes in the box)
--   SUPPORT  a support built: ring, position, direction, nearest joint, the parity hypothesis
--   SELECTED (two-layers), MINED, CURSOR, ANSWER, REFUSED, NOTE; on Done: BUILT (every rail, ramp and support,
--            ghosts too, in build order by unit_number, prepared ones marked), SUMMARY (items used), BP (the area)
--   support-spots                                                          D7 item 2
--   plan-ramp, plan-end, plan-turn, plan-diagonal, plan-down, plan-ghost   D7 item 3, one drag each
--   two-layers                                                             D7 item 6
-- The world: lab tiles over each case's area with everything else in it removed, peaceful, no enemies, always
-- day, every technology researched, elevated rails allowed for the force.
-- Only documented API (doc-html/runtime-api.json, 2.1.28) is used.

local CASE = require("case")
local OUT = "bpd-m5-elevated/"
local DIR = OUT .. CASE .. "/"
local SHOT_W, SHOT_H = 1099, 789
local player, surface, scratch
local GROUND, ELEVATED
local lines = {}
local attended = false

local GOLD, BLUE, CYAN = { 1, 0.8, 0.1 }, { 0.8, 0.9, 1 }, { 0.2, 0.9, 1 }

local function json(t) return helpers.table_to_json(t) end
local function flush() helpers.write_file(OUT .. CASE .. ".txt", table.concat(lines, "\n") .. "\n", false) end
local function log(t) lines[#lines + 1] = t; if attended then flush() end end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end
local function P(p) return { x = p.x or p[1], y = p.y or p[2] } end
local function dist(a, b) a, b = P(a), P(b); return math.sqrt((a.x - b.x) ^ 2 + (a.y - b.y) ^ 2) end
local function r3(v) return math.floor(v * 1000 + 0.5) / 1000 end

local function create(spec)
  spec.force = spec.force or "player"
  local e = surface.create_entity(spec)
  if not e then
    local p = P(spec.position)
    error("could not create " .. spec.name .. " at " .. p.x .. "," .. p.y)
  end
  return e
end

-- A real entity at (x, y), or at the next grid parity the game accepts (rails sit on a 2-tile grid).
local PARITIES = { { 0, 0 }, { 1, 1 }, { 1, 0 }, { 0, 1 } }
local function first(name, x, y, dir)
  local errs = {}
  for _, p in ipairs(PARITIES) do
    local ok, e = pcall(create, { name = name, position = { x + p[1], y + p[2] }, direction = dir })
    if ok then return e end
    errs[#errs + 1] = tostring(e)
  end
  error(table.concat(errs, " | "))
end

-- Both answers: by hand (manual: what the reach rule refuses) and as a pasted ghost.
local function can(name, position, direction)
  local spec = { name = name, position = position, direction = direction or 0, force = "player",
    build_check_type = defines.build_check_type.manual }
  local m = surface.can_place_entity(spec)
  spec.build_check_type = defines.build_check_type.blueprint_ghost
  local g = surface.can_place_entity(spec)
  return { manual = m, ghost = g }
end

local function ground(left, top, right, bottom)
  surface.request_to_generate_chunks({ (left + right) / 2, (top + bottom) / 2 },
    math.ceil(math.max(right - left, bottom - top) / 64) + 1)
  surface.force_generate_chunk_requests()
  local area = { { left, top }, { right, bottom } }
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = area })
  local tiles = {}
  for x = left, right - 1 do for y = top, bottom - 1 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
end

-- Supports' grid parity, the working hypothesis (D1): direction 0 at (odd, even), 4 at (even, odd), 2 and 6 at
-- (odd, odd), by direction mod 8.
local function odd(v) return math.abs(v - 2 * math.floor(v / 2) - 1) < 0.01 end
local function even(v) return math.abs(v - 2 * math.floor(v / 2)) < 0.01 end
local function parity_fits(p, dir)
  local d = dir % 8
  if d == 0 then return odd(p.x) and even(p.y) end
  if d == 4 then return even(p.x) and odd(p.y) end
  if d == 2 or d == 6 then return odd(p.x) and odd(p.y) end
  return false
end

-- ---- Track by the game's own ends and extensions ----

local STRAIGHTS = { ["straight-rail"] = true, ["half-diagonal-rail"] = true,
  ["elevated-straight-rail"] = true, ["elevated-half-diagonal-rail"] = true }
local CURVES = { ["curved-rail-a"] = true, ["curved-rail-b"] = true,
  ["elevated-curved-rail-a"] = true, ["elevated-curved-rail-b"] = true }
local RAIL_TYPES = { "straight-rail", "half-diagonal-rail", "curved-rail-a", "curved-rail-b", "elevated-straight-rail",
  "elevated-half-diagonal-rail", "elevated-curved-rail-a", "elevated-curved-rail-b", "rail-ramp", "rail-support" }

local function dirvec(d) local a = d * math.pi / 8; return math.sin(a), -math.cos(a) end
local function layer_name(l) return l == ELEVATED and "elevated" or "ground" end
local function loc(l)
  if not l then return nil end
  return { position = P(l.position), direction = l.direction, layer = layer_name(l.rail_layer) }
end

local function end_at(rail, pos)
  for _, d in ipairs({ defines.rail_direction.front, defines.rail_direction.back }) do
    local re = rail.get_rail_end(d)
    if dist(re.location.position, pos) < 0.01 then return re end
  end
end

local function end_toward(rail, dx, dy)
  local best, score
  for _, d in ipairs({ defines.rail_direction.front, defines.rail_direction.back }) do
    local re = rail.get_rail_end(d)
    local p = re.location.position
    local s = (p.x - rail.position.x) * dx + (p.y - rail.position.y) * dy
    if not score or s > score then best, score = re, s end
  end
  return best
end

-- A chain grows from its end `re`. rails[k]'s forward end is joints[k]; joints[1] is the first rail's forward
-- end (along 0), so rails[k] (k >= 2) runs from joints[k - 1] to joints[k].
local function new_chain(rail, dx, dy)
  local re = end_toward(rail, dx, dy)
  local l = re.location
  return { re = re, rails = { rail }, along = 0, joints = { { position = P(l.position), direction = l.direction, along = 0 } } }
end

-- A chain from joint k of another chain (a switch): its first rail is that chain's rails[k].
local function branch(chain, k)
  local rail, j = chain.rails[k], chain.joints[k]
  local re = end_at(rail, j.position)
  return { re = re, rails = { rail }, along = 0, base_along = j.along,
    joints = { { position = P(j.position), direction = j.direction, along = 0 } } }
end

-- kind: "straight" (the straightest straight piece onward), "left" or "right" (a curve to that side; y is down,
-- so a left turn from east heads north). The extension's goal stays on the end's layer.
local function pick(chain, kind)
  local l = chain.re.location
  local here = l.position
  local hx, hy = dirvec(l.direction)
  local best, bestscore
  for _, x in ipairs(chain.re.get_rail_extensions("rail")) do
    if x.goal.rail_layer == l.rail_layer then
      local gx, gy = x.goal.position.x - here.x, x.goal.position.y - here.y
      local len = math.sqrt(gx * gx + gy * gy) + 1e-9
      local cross, dot = (hx * gy - hy * gx) / len, (hx * gx + hy * gy) / len
      local fits = dot > 0 and ((kind == "straight" and STRAIGHTS[x.name])
        or (kind == "left" and CURVES[x.name] and cross < 0) or (kind == "right" and CURVES[x.name] and cross > 0))
      if fits then
        local score = kind == "straight" and math.abs(cross) or 0
        if not bestscore or score < bestscore then best, bestscore = x, score end
      end
    end
  end
  if not best then error("no " .. kind .. " extension from " .. here.x .. "," .. here.y) end
  return best
end

local function add(chain, ext)
  local rail = surface.find_entity(ext.name, ext.position)
  if not (rail and rail.valid and rail.name == ext.name and rail.direction == ext.direction) then
    rail = create({ name = ext.name, position = ext.position, direction = ext.direction })
  end
  chain.re = end_at(rail, ext.goal.position)
  if not chain.re then error("the new " .. ext.name .. " has no end at its goal") end
  chain.along = chain.along + (rail.rail_length or 0)
  chain.rails[#chain.rails + 1] = rail
  local l = chain.re.location
  chain.joints[#chain.joints + 1] = { position = P(l.position), direction = l.direction, along = chain.along }
  return rail
end

local function extend(chain, kind) return add(chain, pick(chain, kind)) end
local function path(chain, steps) for _, s in ipairs(steps) do for _ = 1, s[2] do extend(chain, s[1]) end end end

local function support(position, direction, label, joint)
  local s = create({ name = "rail-support", position = position, direction = direction })
  log("SUPPORT " .. json({ case = label, asked = P(position), asked_direction = direction, joint = joint,
    position = P(s.position), direction = s.direction }))
  return s
end
local function support_at(j, label) return support(j.position, j.direction % 8, label, { position = j.position, direction = j.direction }) end

local function signal_at(name, l)
  if not l then return nil end
  return create({ name = name, position = l.position, direction = l.direction, rail_layer = l.rail_layer })
end

-- Destroy rails[k], test it, build it again.
local function retest(chain, k)
  local r = chain.rails[k]
  local spec = { name = r.name, position = P(r.position), direction = r.direction }
  local len = r.rail_length
  r.destroy()
  local a = can(spec.name, spec.position, spec.direction)
  chain.rails[k] = create({ name = spec.name, position = spec.position, direction = spec.direction })
  return a, spec, len
end

-- ---- Shots and views, for the unattended cases ----

local SHOTS, LAYOUTS = {}, {}
local function view(file, what, x, y, zoom)
  SHOTS[#SHOTS + 1] = { file = file, what = what, x = x, y = y, zoom = zoom or 1, width = SHOT_W, height = SHOT_H }
end
local function centre_of(ents)
  local x0, y0, x1, y1
  for _, e in ipairs(ents) do
    if e and e.valid then
      local p = e.position
      x0, y0 = math.min(x0 or p.x, p.x), math.min(y0 or p.y, p.y)
      x1, y1 = math.max(x1 or p.x, p.x), math.max(y1 or p.y, p.y)
    end
  end
  if not x0 then return { x = 0, y = 0 }, { { 0, 0 }, { 0, 0 } } end
  return { x = (x0 + x1) / 2, y = (y0 + y1) / 2 }, { { x0 - 10, y0 - 10 }, { x1 + 10, y1 + 10 } }
end
local function all_in(chains, extra)
  local out = {}
  for _, c in ipairs(chains) do for _, r in ipairs(c.rails) do out[#out + 1] = r end end
  for _, e in pairs(extra or {}) do if e then out[#out + 1] = e end end
  return out
end

-- The layout as a blueprint, and the offset from its coordinates to the world's (world = blueprint + offset).
local function layout_record(id, ents)
  local c, area = centre_of(ents)
  local rec = { layout = id, centre = c, entities = {} }
  for _, e in ipairs(ents) do
    if e and e.valid then
      local item = { name = e.name, position = P(e.position), direction = e.direction }
      if e.type == "rail-signal" or e.type == "rail-chain-signal" then item.rail_layer = layer_name(e.rail_layer) end
      if e.train then item.orientation = e.orientation end
      rec.entities[#rec.entities + 1] = item
    end
  end
  try("blueprint " .. id, function()
    local stack = scratch[1]
    stack.set_stack({ name = "blueprint" })
    stack.create_blueprint({ surface = surface, force = "player", area = area, include_trains = true,
      include_station_names = true, include_fuel = true, always_include_tiles = false })
    if not stack.is_blueprint_setup() then return end
    rec.blueprint = stack.export_stack()
    local bp = stack.get_blueprint_entities() or {}
    local e1 = bp[1]
    if e1 then
      for _, w in ipairs(surface.find_entities_filtered({ area = area, name = e1.name })) do
        local dx, dy = w.position.x - e1.position.x, w.position.y - e1.position.y
        local ok = true
        for _, b in ipairs(bp) do
          if not surface.find_entity(b.name, { b.position.x + dx, b.position.y + dy }) then ok = false; break end
        end
        if ok then rec.offset = { x = dx, y = dy }; break end
      end
    end
  end)
  LAYOUTS[#LAYOUTS + 1] = rec
  return c
end

local function take_shots()
  for _, s in ipairs(SHOTS) do
    if try("shot " .. s.file, game.take_screenshot, { surface = surface, position = { s.x, s.y }, zoom = s.zoom,
        resolution = { s.width, s.height }, path = DIR .. s.file, anti_alias = false, show_entity_info = false,
        daytime = 0 }) then
      log("SHOT " .. s.file .. " " .. s.what)
    end
  end
  helpers.write_file(DIR .. "views.json", json({ shots = SHOTS, layouts = LAYOUTS }), false)
end

local function cell(i, size, cols) return { x = (i % cols) * size, y = math.floor(i / cols) * size } end

-- =====================================================================================================
-- reach (D7 item 1). Each entry is one test in its own 128-tile cell; positions are offsets in the cell.
-- first = { name, x, y, direction } of the first piece (or ramp); heading = the way the chain grows from it.
-- =====================================================================================================

local REACH = {
  -- one support, pieces at growing distances (curves: centre and far end both recorded, D3 (a) against (c))
  { id = "grow-straight", kind = "grow", first = { "elevated-straight-rail", 9, 65, 4 }, heading = { 1, 0 }, steps = { { "straight", 14 } } },
  { id = "grow-diagonal", kind = "grow", first = { "elevated-straight-rail", 8, 100, 2 }, heading = { 1, -1 }, steps = { { "straight", 12 } } },
  { id = "grow-curve", kind = "grow", first = { "elevated-straight-rail", 9, 101, 4 }, heading = { 1, 0 }, steps = { { "left", 8 } } },
  { id = "grow-curve-after-2", kind = "grow", first = { "elevated-straight-rail", 9, 101, 4 }, heading = { 1, 0 }, steps = { { "straight", 1 }, { "left", 8 } } },
  { id = "grow-curve-after-4", kind = "grow", first = { "elevated-straight-rail", 9, 101, 4 }, heading = { 1, 0 }, steps = { { "straight", 2 }, { "left", 8 } } },
  { id = "grow-curve-after-6", kind = "grow", first = { "elevated-straight-rail", 9, 101, 4 }, heading = { 1, 0 }, steps = { { "straight", 3 }, { "left", 8 } } },
  { id = "grow-curve-from-diagonal", kind = "grow", first = { "elevated-straight-rail", 8, 100, 2 }, heading = { 1, -1 }, steps = { { "left", 8 } } },
  -- two supports `gap` pieces apart, the pieces between them tested (D3 (a) or (b))
  { id = "pair-straight-20", kind = "pair", first = { "elevated-straight-rail", 9, 65, 4 }, heading = { 1, 0 }, gap = 10 },
  { id = "pair-straight-22", kind = "pair", first = { "elevated-straight-rail", 9, 65, 4 }, heading = { 1, 0 }, gap = 11 },
  { id = "pair-straight-24", kind = "pair", first = { "elevated-straight-rail", 9, 65, 4 }, heading = { 1, 0 }, gap = 12 },
  { id = "pair-diagonal-7", kind = "pair", first = { "elevated-straight-rail", 8, 110, 2 }, heading = { 1, -1 }, gap = 7 },
  { id = "pair-diagonal-8", kind = "pair", first = { "elevated-straight-rail", 8, 110, 2 }, heading = { 1, -1 }, gap = 8 },
  -- a support off an odd-heading curve-A/curve-B joint, on its own direction's parity (Raised 90's (927, 528)
  -- beside the joint at (928, 527)); track east, then `curves` curve pieces to the left end on the joint.
  { id = "off-joint-heading-1", kind = "off-joint", curves = 3, support_dir = 0, steps = { { "left", 1 }, { "straight", 10 } } },
  { id = "off-joint-heading-3", kind = "off-joint", curves = 1, support_dir = 4, steps = { { "left", 3 }, { "straight", 10 } } },
  -- a second track 4 tiles beside the supported one: not joined; joined only far away (along or straight line)
  { id = "side-apart", kind = "side", offset = -4 },
  { id = "side-joined", kind = "side", joined = true, branch = { { "left", 1 }, { "straight", 1 }, { "right", 1 } } },
  -- collisions between layers: a supported piece over ground things, and ground things under it
  { id = "layers", kind = "layers" },
  -- elevated pieces over a ramp, not joined to it: across and along
  { id = "over-ramp", kind = "over-ramp" },
  -- signals on the spots at both ends of a ramp
  { id = "ramp-signals", kind = "ramp-signals" },
  -- the ramp as holder, last: straight on (9), then pieces whose ends and centres fall near 9 (ramp's top = along 0):
  -- curve-A + half-diagonal (end 9.60, centre 7.37), curve-A + curve-B (10.21, 7.67), k straights + curve-A
  -- (2k + 5.13, 2k + 2.57)
  { id = "ramp-straight", kind = "grow", holder = "ramp", first = { "rail-ramp", 20, 65, 4 }, heading = { 1, 0 }, steps = { { "straight", 10 } } },
  { id = "ramp-a-half-diagonal", kind = "grow", holder = "ramp", first = { "rail-ramp", 20, 101, 4 }, heading = { 1, 0 }, steps = { { "left", 1 }, { "straight", 1 } } },
  { id = "ramp-a-b", kind = "grow", holder = "ramp", first = { "rail-ramp", 20, 101, 4 }, heading = { 1, 0 }, steps = { { "left", 2 } } },
  { id = "ramp-1-straight-a", kind = "grow", holder = "ramp", first = { "rail-ramp", 20, 101, 4 }, heading = { 1, 0 }, steps = { { "straight", 1 }, { "left", 1 } } },
  { id = "ramp-2-straights-a", kind = "grow", holder = "ramp", first = { "rail-ramp", 20, 101, 4 }, heading = { 1, 0 }, steps = { { "straight", 2 }, { "left", 1 } } },
  { id = "ramp-3-straights-a", kind = "grow", holder = "ramp", first = { "rail-ramp", 20, 101, 4 }, heading = { 1, 0 }, steps = { { "straight", 3 }, { "left", 1 } } },
  { id = "ramp-4-straights-a", kind = "grow", holder = "ramp", first = { "rail-ramp", 20, 101, 4 }, heading = { 1, 0 }, steps = { { "straight", 4 }, { "left", 1 } } },
}

local function reach_line(t) log("REACH " .. json(t)) end

-- Grow `chain` by `steps`, testing each piece before building it. Along is counted from the chain's end as it
-- stands (the holder's joint); straight-line distances from `holder_pos`.
local function grow_from(id, chain, holder_pos, steps, extra)
  local base = chain.along
  local joint = P(chain.re.location.position)
  local refused, i = 0, 0
  for _, s in ipairs(steps) do
    for _ = 1, s[2] do
      i = i + 1
      local ext = pick(chain, s[1])
      local a = can(ext.name, ext.position, ext.direction)
      local near_pos, near_along = P(chain.re.location.position), chain.along - base
      local rail = add(chain, ext)
      local len = rail.rail_length
      local t = { case = id, test = "grow", holder_at = holder_pos, joint = joint, piece = i,
        name = ext.name, position = P(ext.position), direction = ext.direction, length = r3(len),
        along_near = r3(near_along), along_far = r3(chain.along - base), along_centre = r3(near_along + len / 2),
        straight_near = r3(dist(holder_pos, near_pos)), straight_far = r3(dist(holder_pos, ext.goal.position)),
        straight_position = r3(dist(holder_pos, ext.position)), manual = a.manual, ghost = a.ghost }
      for k, v in pairs(extra or {}) do t[k] = v end
      reach_line(t)
      if not a.manual then refused = refused + 1 end
      if refused >= 3 then return end
    end
  end
end

local R = {}

function R.grow(c, o)
  local f = c.first
  local chain = new_chain(first(f[1], o.x + f[2], o.y + f[3], f[4]), c.heading[1], c.heading[2])
  local holder = chain.joints[1]
  local s
  if c.holder ~= "ramp" then s = support_at(holder, c.id) end
  grow_from(c.id, chain, holder.position, c.steps, { holder = c.holder or "support" })
  return all_in({ chain }, { s })
end

function R.pair(c, o)
  local margin = 3
  local f = c.first
  local chain = new_chain(first(f[1], o.x + f[2], o.y + f[3], f[4]), c.heading[1], c.heading[2])
  path(chain, { { "straight", margin + c.gap + 3 } })
  local ia, ib = 1 + margin, 1 + margin + c.gap
  local A, B = chain.joints[ia], chain.joints[ib]
  local sa, sb = support_at(A, c.id), support_at(B, c.id)
  for k = ia + 1, ib do
    local a, spec, len = retest(chain, k)
    local jn, jf = chain.joints[k - 1], chain.joints[k]
    reach_line({ case = c.id, test = "between", gap = r3(B.along - A.along), piece = k - ia,
      name = spec.name, position = spec.position, direction = spec.direction, length = r3(len),
      from_a = { near = r3(jn.along - A.along), far = r3(jf.along - A.along), centre = r3(jn.along - A.along + len / 2) },
      from_b = { near = r3(B.along - jf.along), far = r3(B.along - jn.along), centre = r3(B.along - jf.along + len / 2) },
      manual = a.manual, ghost = a.ghost })
  end
  if not (sa.valid and sb.valid) then log("NOTE " .. c.id .. ": a support was lost when a piece above it was destroyed") end
  return all_in({ chain }, { sa, sb })
end

R["off-joint"] = function(c, o)
  local chain = new_chain(first("elevated-straight-rail", o.x + 9, o.y + 101, 4), 1, 0)
  path(chain, { { "straight", 2 }, { "left", c.curves } })
  local J = chain.joints[#chain.joints]
  local best
  for dx = -2, 2 do
    for dy = -2, 2 do
      local p = { x = math.floor(J.position.x) + dx, y = math.floor(J.position.y) + dy }
      local d = dist(p, J.position)
      if d > 0.01 and parity_fits(p, c.support_dir) and (not best or d < best.d - 1e-6) then best = { p = p, d = d } end
    end
  end
  if not best then error("no spot on the parity near " .. J.position.x .. "," .. J.position.y) end
  local s = support(best.p, c.support_dir, c.id, { position = J.position, direction = J.direction })
  grow_from(c.id, chain, P(s.position), c.steps, { holder = "support off the joint",
    joint_direction = J.direction, support_to_joint = r3(dist(s.position, J.position)) })
  return all_in({ chain }, { s })
end

function R.side(c, o)
  local chain = new_chain(first("elevated-straight-rail", o.x + 9, o.y + 65, 4), 1, 0)
  local ents
  if not c.joined then
    path(chain, { { "straight", 14 } })
    local S = chain.joints[8]
    local s = support_at(S, c.id)
    local side = {}
    for k = 2, #chain.rails do
      local m = chain.rails[k]
      side[#side + 1] = create({ name = "elevated-straight-rail", position = { m.position.x, m.position.y + c.offset }, direction = 4 })
    end
    for k, r in ipairs(side) do
      if math.abs(r.position.x - S.position.x) <= 13 then
        local spec = { name = r.name, position = P(r.position), direction = r.direction }
        r.destroy()
        local a = can(spec.name, spec.position, spec.direction)
        side[k] = create({ name = spec.name, position = spec.position, direction = spec.direction })
        local e1, e2 = { spec.position.x - 1, spec.position.y }, { spec.position.x + 1, spec.position.y }
        reach_line({ case = c.id, test = "side", joined = false, support_at = S.position, name = spec.name,
          position = spec.position, direction = spec.direction, offset = c.offset,
          straight_near = r3(math.min(dist(S.position, e1), dist(S.position, e2))),
          straight_far = r3(math.max(dist(S.position, e1), dist(S.position, e2))),
          straight_position = r3(dist(S.position, spec.position)), along = "not joined", manual = a.manual, ghost = a.ghost })
      end
    end
    ents = all_in({ chain }, side); ents[#ents + 1] = s
  else
    path(chain, { { "straight", 40 } })
    local S = chain.joints[30]
    local s = support_at(S, c.id)
    local b = branch(chain, 3)
    path(b, c.branch)
    while b.joints[#b.joints].position.x < S.position.x + 14 do extend(b, "straight") end
    for k = 2, #b.rails do
      local r = b.rails[k]
      if r.name == "elevated-straight-rail" and r.direction % 8 == 4 and math.abs(r.position.x - S.position.x) <= 13 then
        local a, spec, len = retest(b, k)
        local back = S.along - b.base_along
        local jn, jf = b.joints[k - 1], b.joints[k]
        reach_line({ case = c.id, test = "side", joined = true, support_at = S.position, name = spec.name,
          position = spec.position, direction = spec.direction, offset = r3(spec.position.y - S.position.y),
          straight_near = r3(dist(S.position, jn.position)), straight_far = r3(dist(S.position, jf.position)),
          straight_position = r3(dist(S.position, spec.position)),
          along_near = r3(back + jn.along), along_far = r3(back + jf.along), along_centre = r3(back + jn.along + len / 2),
          manual = a.manual, ghost = a.ghost })
      end
    end
    ents = all_in({ chain, b }); ents[#ents + 1] = s
  end
  return ents
end

-- The piece tested is rails[3] (2 to 4 tiles from the support). Each obstacle in turn: under the missing piece
-- (can the piece be built over it?), then under the built piece (can the obstacle be built under it?).
local OBSTACLES = {
  { "ground track along", "straight-rail", 0, 0, 4 },
  { "ground track across", "straight-rail", 0, 0, 0 },
  { "chest", "iron-chest", 0.5, 0.5, 0 },
  { "assembler", "assembling-machine-1", 0.5, 0.5, 0 },
}
function R.layers(c, o)
  local chain = new_chain(first("elevated-straight-rail", o.x + 9, o.y + 65, 4), 1, 0)
  path(chain, { { "straight", 6 } })
  local s = support_at(chain.joints[1], c.id)
  local k = 3
  for _, ob in ipairs(OBSTACLES) do
    local r = chain.rails[k]
    local spec = { name = r.name, position = P(r.position), direction = r.direction }
    local opos = { spec.position.x + ob[3], spec.position.y + ob[4] }
    r.destroy()
    local thing = create({ name = ob[2], position = opos, direction = ob[5] })
    local piece_over = can(spec.name, spec.position, spec.direction)
    thing.destroy()
    chain.rails[k] = create({ name = spec.name, position = spec.position, direction = spec.direction })
    local under = can(ob[2], opos, ob[5])
    reach_line({ case = c.id, test = "layers", obstacle = ob[1], obstacle_name = ob[2], obstacle_at = P(opos),
      piece = spec.name, position = spec.position, along_far_from_support = 4,
      piece_over_obstacle = piece_over, obstacle_under_piece = under })
  end
  return all_in({ chain }, { s })
end

local function near_joint(chain, target, axis)
  local best
  for k, j in ipairs(chain.joints) do
    if not best or math.abs(j.position[axis] - target) < math.abs(chain.joints[best].position[axis] - target) then best = k end
  end
  return best
end

R["over-ramp"] = function(c, o)
  local ramp = first("rail-ramp", o.x + 40, o.y + 65, 4)
  local rp = P(ramp.position)
  -- across: a north-south elevated run over the ramp's middle, supported about 6 tiles off the ramp's side
  local across = new_chain(first("elevated-straight-rail", rp.x + 1, rp.y - 15, 0), 0, 1)
  path(across, { { "straight", 14 } })
  local ja = near_joint(across, rp.y - 6, "y")
  local s1 = support_at(across.joints[ja], c.id)
  for k = 2, #across.rails do
    local r = across.rails[k]
    if math.abs(r.position.y - rp.y) <= 4 then
      local a, spec = retest(across, k)
      reach_line({ case = c.id, test = "across-ramp", ramp_at = rp, name = spec.name, position = spec.position,
        direction = spec.direction, along_far_from_support = r3(math.abs(across.joints[k].along - across.joints[ja].along)),
        manual = a.manual, ghost = a.ghost })
    end
  end
  -- along: an east-west elevated run from the west over the ramp's lower half, on its centre line, not joined
  local along = new_chain(first("elevated-straight-rail", rp.x - 23, rp.y, 4), 1, 0)
  while along.joints[#along.joints].position.x < rp.x do extend(along, "straight") end
  local jb = near_joint(along, rp.x - 12, "x")
  local s2 = support_at(along.joints[jb], c.id)
  for k = jb + 1, #along.rails do
    local a, spec = retest(along, k)
    reach_line({ case = c.id, test = "along-ramp", ramp_at = rp, name = spec.name, position = spec.position,
      direction = spec.direction, along_far_from_support = r3(along.joints[k].along - along.joints[jb].along),
      manual = a.manual, ghost = a.ghost })
  end
  return all_in({ across, along }, { ramp, s1, s2 })
end

R["ramp-signals"] = function(c, o)
  local ramp = first("rail-ramp", o.x + 40, o.y + 65, 4)
  local low = new_chain(ramp, -1, 0); path(low, { { "straight", 4 } })
  local high = new_chain(ramp, 1, 0); path(high, { { "straight", 4 } })
  local s = support_at(high.joints[3], c.id)
  for _, d in ipairs({ "front", "back" }) do
    local re = ramp.get_rail_end(defines.rail_direction[d])
    for _, spot in ipairs({ "in_signal_location", "out_signal_location", "alternative_in_signal_location", "alternative_out_signal_location" }) do
      local l = re[spot]
      if l then
        for _, name in ipairs({ "rail-signal", "rail-chain-signal" }) do
          local a = can(name, l.position, l.direction)
          local ok, e = pcall(create, { name = name, position = l.position, direction = l.direction, rail_layer = l.rail_layer })
          local made = ok and { position = P(e.position), direction = e.direction, rail_layer = layer_name(e.rail_layer) } or tostring(e)
          if ok then e.destroy() end
          reach_line({ case = c.id, test = "ramp-signal", ramp_end = d, ramp_end_at = loc(re.location), spot = spot,
            spot_at = loc(l), name = name, manual = a.manual, ghost = a.ghost, created = made,
            note = "can_place_entity takes no rail_layer; created: create_entity with the spot's layer" })
        end
      end
    end
  end
  return all_in({ low, high }, { s })
end

local function run_reach()
  local function proto(name)
    local p = prototypes.entity[name]
    local t = { name = name }
    for _, k in ipairs({ "support_range", "snap_to_spots_distance", "build_grid_size" }) do
      local ok, v = pcall(function() return p[k] end)
      if ok then t[k] = v end
    end
    return t
  end
  log("PROTO " .. json({ proto("rail-support"), proto("rail-ramp") }))
  for i, c in ipairs(REACH) do
    local o = cell(i - 1, 128, 6)
    try("reach " .. c.id, function()
      local ents = R[c.kind](c, o)
      local centre = layout_record(c.id, ents)
      view(c.id .. ".png", "reach case " .. c.id, centre.x, centre.y, 0.5)
    end)
  end
end

-- =====================================================================================================
-- pictures (D7 item 4). Each layout in its own 64-tile cell, o its centre; build(o) returns its entities.
-- =====================================================================================================

local function lone(name, dir) return function(o) return { first(name, o.x + 1, o.y + 1, dir) } end end
local function run_e(o, n) local c = new_chain(first("elevated-straight-rail", o.x + 1, o.y + 1, 4), 1, 0); path(c, { { "straight", n } }); return c end

-- A ramp with ground track at its foot and supported elevated track at its top. With `loco`, a locomotive on
-- ground track placed to overlap the ramp's raised part on screen (the split between its two render layers):
-- north and south ramps, on east-west track crossing 1 tile beyond the elevated end, under the elevated straight
-- joined there (the ramp's box ends at 7.6, the end is at 8); east and west ramps, on parallel track 4 tiles
-- north (screen-up) of the ramp's centre line (at 2 the boxes overlap), level with the ramp's upper half.
local function ramp_layout(dir, opts)
  opts = opts or {}
  return function(o)
    local hx, hy = dirvec(dir)
    local ramp = first("rail-ramp", o.x, o.y, dir)
    local low = new_chain(ramp, -hx, -hy); path(low, { { "straight", 3 } })
    local high = new_chain(ramp, hx, hy); path(high, { { "straight", 3 } })
    local ents = all_in({ low, high }, { ramp, support_at(high.joints[3], "pictures") })
    if opts.signals then
      for _, d in ipairs({ "front", "back" }) do
        local re = ramp.get_rail_end(defines.rail_direction[d])
        ents[#ents + 1] = signal_at("rail-signal", re.in_signal_location)
        ents[#ents + 1] = signal_at("rail-chain-signal", re.out_signal_location)
      end
    end
    if opts.loco then
      local top = high.joints[1].position
      local rp = P(ramp.position)
      local tx, ty, at
      if dir == 0 or dir == 8 then
        tx, ty = top.x, top.y + hy
        at = { top.x, ty }
      else
        tx, ty = rp.x, rp.y - 4
        at = { rp.x + hx * 4, ty }
      end
      local sx = tx - 11
      if even(sx) then sx = sx + 1 end -- east-west straights stand at odd x
      local g = new_chain(first("straight-rail", sx, ty, 4), 1, 0)
      path(g, { { "straight", 10 } })
      for _, r in ipairs(g.rails) do ents[#ents + 1] = r end
      local ok, e = pcall(create, { name = "locomotive", position = at, orientation = 0.25 })
      if ok then
        ents[#ents + 1] = e
        log("TRAIN " .. json({ case = "picture ramp", ramp_direction = dir, ramp_at = rp, asked = P(at),
          position = P(e.position), orientation = e.orientation }))
      else log("ERR picture locomotive " .. tostring(e)) end
    end
    return ents
  end
end

local PICTURES = {
  { id = "lone-straight-ew", build = lone("elevated-straight-rail", 4) },
  { id = "lone-straight-ns", build = lone("elevated-straight-rail", 0) },
  { id = "lone-diagonal-ne", build = lone("elevated-straight-rail", 2) },
  { id = "lone-diagonal-nw", build = lone("elevated-straight-rail", 6) },
  { id = "lone-half-diagonal", build = lone("elevated-half-diagonal-rail", 0) },
  { id = "lone-curve-a", build = lone("elevated-curved-rail-a", 0) },
  { id = "lone-curve-b", build = lone("elevated-curved-rail-b", 0) },
  { id = "short-run", build = function(o) local c = run_e(o, 5); return all_in({ c }, { support_at(c.joints[3], "pictures") }) end },
  { id = "run-meets-curve", build = function(o)
    local c = new_chain(first("elevated-straight-rail", o.x - 9, o.y + 9, 4), 1, 0)
    path(c, { { "straight", 3 }, { "left", 4 }, { "straight", 2 } })
    return all_in({ c }, { support_at(c.joints[2], "pictures"), support_at(c.joints[#c.joints], "pictures") })
  end },
  { id = "switch", build = function(o)
    local c = new_chain(first("elevated-straight-rail", o.x - 9, o.y + 5, 4), 1, 0)
    path(c, { { "straight", 3 } })
    local b = branch(c, 4)
    path(c, { { "straight", 4 } })
    path(b, { { "left", 4 } })
    return all_in({ c, b }, { support_at(c.joints[2], "pictures") })
  end },
  { id = "open-end", build = function(o) local c = run_e(o, 3); return all_in({ c }, { support_at(c.joints[2], "pictures") }) end },
  { id = "ramp-north", build = ramp_layout(0, { loco = true }) },
  { id = "ramp-east", build = ramp_layout(4, { loco = true }) },
  { id = "ramp-south", build = ramp_layout(8, { loco = true }) },
  { id = "ramp-west", build = ramp_layout(12, { loco = true }) },
  { id = "ramp-signals", build = ramp_layout(4, { signals = true }) },
  { id = "supports-alone", build = function(o)
    local out = {}
    for d = 0, 15 do
      out[#out + 1] = support({ o.x - 14 + (d % 8) * 4, o.y - 3 + math.floor(d / 8) * 8 }, d, "supports-alone")
    end
    return out
  end },
  { id = "supports-under", build = function(o)
    local out = {}
    for _, r in ipairs({ { -12, -6, 4, 1, 0 }, { 8, -10, 0, 0, 1 }, { -12, 10, 2, 1, -1 }, { 8, 10, 6, -1, -1 } }) do
      local c = new_chain(first("elevated-straight-rail", o.x + r[1], o.y + r[2], r[3]), r[4], r[5])
      path(c, { { "straight", 3 } })
      for _, e in ipairs(all_in({ c }, { support_at(c.joints[2], "supports-under") })) do out[#out + 1] = e end
    end
    return out
  end },
  { id = "elevated-signals", build = function(o)
    local c = new_chain(first("elevated-straight-rail", o.x - 9, o.y - 5, 4), 1, 0)
    path(c, { { "straight", 6 } })
    local d = new_chain(first("elevated-straight-rail", o.x - 6, o.y + 12, 2), 1, -1)
    path(d, { { "straight", 4 } })
    local ents = all_in({ c, d }, { support_at(c.joints[3], "pictures"), support_at(d.joints[2], "pictures") })
    for _, ch in ipairs({ c, d }) do
      local re = end_at(ch.rails[4], ch.joints[4].position)
      ents[#ents + 1] = signal_at("rail-signal", re.in_signal_location)
      ents[#ents + 1] = signal_at("rail-chain-signal", re.out_signal_location)
    end
    return ents
  end },
}

local function run_pictures()
  for i, l in ipairs(PICTURES) do
    local o = cell(i - 1, 64, 5)
    o.x, o.y = o.x + 32, o.y + 32
    try("picture " .. l.id, function()
      local ents = l.build(o)
      local centre = layout_record(l.id, ents)
      view(l.id .. ".png", l.id, centre.x, centre.y, 1)
    end)
  end
end

-- =====================================================================================================
-- trains (D7 item 5)
-- =====================================================================================================

local RAMP_OFFSETS = { -8, -6, -4, -2, 0, 2, 4, 6, 8 }   -- along the ramp from its position, toward the top
local RAMP_VEHICLES = { "locomotive", "cargo-wagon" }
local HEADINGS = { { "up", 0.25 }, { "down", 0.75 } }  -- the ramps face east: east is up
local ROWS_PER_SHOT = 4                                -- ramps 6 tiles apart, four to a shot

local function vehicle_record(t, e)
  if e and e.valid then
    t.position, t.orientation = P(e.position), e.orientation
    local ok, dd = pcall(function() return e.draw_data end)
    if ok and dd then t.draw_data = { position = P(dd.position), orientation = dd.orientation, slope = dd.slope, height = dd.height } end
  end
  log("TRAIN " .. json(t))
end

local function try_vehicle(t, name, position, orientation)
  local ok, e = pcall(create, { name = name, position = position, orientation = orientation })
  t.made = ok
  if not ok then t.error = tostring(e) end
  vehicle_record(t, ok and e or nil)
  return ok and e or nil
end

local function run_trains()
  local g = 0
  for _, name in ipairs(RAMP_VEHICLES) do
    for _, h in ipairs(HEADINGS) do
      local gx = g * 80
      local rows = {}
      for r, off in ipairs(RAMP_OFFSETS) do
        try("ramp row", function()
          local ramp = first("rail-ramp", gx, (r - 1) * 6 + 1, 4)
          local low = new_chain(ramp, -1, 0); path(low, { { "straight", 5 } })
          local high = new_chain(ramp, 1, 0); path(high, { { "straight", 5 } })
          local s = support_at(high.joints[4], "trains")
          local rp = P(ramp.position)
          local e = try_vehicle({ case = "ramp", vehicle = name, heading = h[1], offset = off, ramp_at = rp,
            asked = { x = rp.x + off, y = rp.y, orientation = h[2] } }, name, { rp.x + off, rp.y }, h[2])
          rows[#rows + 1] = all_in({ low, high }, { ramp, s, e })
        end)
      end
      for s = 1, #rows, ROWS_PER_SHOT do
        local ents = {}
        for r = s, math.min(s + ROWS_PER_SHOT - 1, #rows) do for _, e in ipairs(rows[r]) do ents[#ents + 1] = e end end
        local id = "ramp-" .. name .. "-" .. h[1] .. "-" .. (math.floor((s - 1) / ROWS_PER_SHOT) + 1)
        local c = layout_record(id, ents)
        view(id .. ".png", name .. " going " .. h[1] .. " the ramp, offset rows " .. s .. " on", c.x, c.y, 1)
      end
      g = g + 1
    end
  end
  local function on(id, o, build)
    try("trains " .. id, function()
      local ents = build(o)
      local c = layout_record(id, ents)
      view(id .. ".png", id, c.x, c.y, 1)
    end)
  end
  -- on elevated straight, diagonal and curve: the only shots of trains on elevated track
  on("elevated-straight", { x = 0, y = 100 }, function(o)
    local c = new_chain(first("elevated-straight-rail", o.x + 1, o.y + 1, 4), 1, 0); path(c, { { "straight", 12 } })
    local m = c.rails[7].position
    local a = try_vehicle({ case = "elevated-straight", vehicle = "locomotive", asked = { x = m.x - 4, y = m.y, orientation = 0.25 } }, "locomotive", { m.x - 4, m.y }, 0.25)
    local b = try_vehicle({ case = "elevated-straight", vehicle = "cargo-wagon", asked = { x = m.x + 4, y = m.y, orientation = 0.25 } }, "cargo-wagon", { m.x + 4, m.y }, 0.25)
    return all_in({ c }, { a, b, support_at(c.joints[7], "trains") })
  end)
  on("elevated-diagonal", { x = 80, y = 120 }, function(o)
    local c = new_chain(first("elevated-straight-rail", o.x, o.y, 2), 1, -1); path(c, { { "straight", 10 } })
    local m = c.rails[6].position
    local a = try_vehicle({ case = "elevated-diagonal", vehicle = "locomotive", asked = { x = m.x - 3, y = m.y + 3, orientation = 0.125 } }, "locomotive", { m.x - 3, m.y + 3 }, 0.125)
    local b = try_vehicle({ case = "elevated-diagonal", vehicle = "cargo-wagon", asked = { x = m.x + 3, y = m.y - 3, orientation = 0.125 } }, "cargo-wagon", { m.x + 3, m.y - 3 }, 0.125)
    return all_in({ c }, { a, b, support_at(c.joints[6], "trains") })
  end)
  on("elevated-curve", { x = 160, y = 120 }, function(o)
    local c = new_chain(first("elevated-straight-rail", o.x + 1, o.y + 1, 4), 1, 0); path(c, { { "straight", 3 }, { "left", 4 }, { "straight", 3 } })
    local m1, m2 = c.rails[5].position, c.rails[7].position
    local a = try_vehicle({ case = "elevated-curve", vehicle = "locomotive", asked = { x = m1.x, y = m1.y, orientation = 0.2 } }, "locomotive", { m1.x, m1.y }, 0.2)
    local b = try_vehicle({ case = "elevated-curve", vehicle = "cargo-wagon", asked = { x = m2.x, y = m2.y, orientation = 0.05 } }, "cargo-wagon", { m2.x, m2.y }, 0.05)
    return all_in({ c }, { a, b, support_at(c.joints[2], "trains") })
  end)
  -- can_place_entity (direction 4: east) and then create_entity, for a vehicle where another stands
  local function test(t, name, position)
    local a = can(name, position, 4)
    t.manual, t.ghost = a.manual, a.ghost
    try_vehicle(t, name, position, 0.25)
  end
  on("under-elevated", { x = 0, y = 180 }, function(o)
    local up = new_chain(first("elevated-straight-rail", o.x + 1, o.y + 1, 4), 1, 0); path(up, { { "straight", 10 } })
    local m = P(up.rails[6].position)
    local a = try_vehicle({ case = "under-elevated", step = "elevated locomotive, before any ground track", asked = m }, "locomotive", m, 0.25)
    local down = new_chain(first("straight-rail", m.x - 10, m.y, 4), 1, 0); path(down, { { "straight", 10 } })
    test({ case = "under-elevated", step = "ground locomotive under it", asked = m }, "locomotive", m)
    return all_in({ up, down }, { a })
  end)
  on("over-ground", { x = 80, y = 180 }, function(o)
    local down = new_chain(first("straight-rail", o.x + 1, o.y + 1, 4), 1, 0); path(down, { { "straight", 10 } })
    local m = P(down.rails[6].position)
    local a = try_vehicle({ case = "over-ground", step = "ground locomotive, before any elevated track", asked = m }, "locomotive", m, 0.25)
    local up = new_chain(first("elevated-straight-rail", m.x - 10, m.y, 4), 1, 0); path(up, { { "straight", 10 } })
    test({ case = "over-ground", step = "elevated locomotive over it", asked = m }, "locomotive", m)
    return all_in({ up, down }, { a })
  end)
  local OTHERS = { 8, 6, 4, 2, 0 }
  on("ramp-two", { x = 160, y = 180 }, function(o)
    local ramp = first("rail-ramp", o.x, o.y + 1, 4)
    local low = new_chain(ramp, -1, 0); path(low, { { "straight", 5 } })
    local high = new_chain(ramp, 1, 0); path(high, { { "straight", 5 } })
    local rp = P(ramp.position)
    local a = try_vehicle({ case = "ramp-two", step = "first locomotive", asked = { x = rp.x - 4, y = rp.y } }, "locomotive", { rp.x - 4, rp.y }, 0.25)
    for _, off in ipairs(OTHERS) do
      local t = { case = "ramp-two", step = "second vehicle (can_place only)", offset_from_first = off, asked = { x = rp.x - 4 + off, y = rp.y } }
      local cp = can("locomotive", t.asked, 4)
      t.manual, t.ghost = cp.manual, cp.ghost
      log("TRAIN " .. json(t))
    end
    test({ case = "ramp-two", step = "second locomotive created 8 ahead", asked = { x = rp.x + 4, y = rp.y } }, "locomotive", { rp.x + 4, rp.y })
    return all_in({ low, high }, { ramp, a })
  end)
  on("elevated-two", { x = 240, y = 180 }, function(o)
    local c = new_chain(first("elevated-straight-rail", o.x + 1, o.y + 1, 4), 1, 0); path(c, { { "straight", 12 } })
    local m = P(c.rails[5].position)
    local a = try_vehicle({ case = "elevated-two", step = "first locomotive", asked = m }, "locomotive", m, 0.25)
    for _, off in ipairs(OTHERS) do
      local t = { case = "elevated-two", step = "second vehicle (can_place only)", offset_from_first = off, asked = { x = m.x + off, y = m.y } }
      local cp = can("locomotive", t.asked, 4)
      t.manual, t.ghost = cp.manual, cp.ghost
      log("TRAIN " .. json(t))
    end
    return all_in({ c }, { a })
  end)
end

local UNATTENDED = {
  reach = { run = run_reach, area = { -16, -16, 6 * 128 + 16, 5 * 128 + 16 } },
  pictures = { run = run_pictures, area = { -16, -16, 5 * 64 + 16, 5 * 64 + 16 } },
  trains = { run = run_trains, area = { -40, -16, 360, 230 } },
}

-- =====================================================================================================
-- The cases by the user (D7 items 2, 3, 6)
-- =====================================================================================================

local rings = {}      -- { name, x, y, what, result }
local answers = {}    -- question id -> choice
local state = { order = 0, prepared = {}, joints = {}, pending = {}, area = nil, counts0 = nil, last_cursor = nil }
local CASES = {}

-- up: draw the ring that many tiles north of (x, y), where elevated track at (x, y) is drawn (3 tiles up); the
-- ring is still recorded at (x, y), the position the game gives what is built there.
local function ring(name, x, y, what, small, up)
  local dy = up or 0
  rendering.draw_circle({ color = GOLD, radius = small and 0.25 or 0.4, width = small and 2 or 3, filled = false,
    target = { x, y - dy }, surface = surface })
  rendering.draw_text({ text = name, surface = surface, target = { x, y - dy + (small and 0.25 or 0.5) }, color = GOLD,
    scale = small and 0.8 or 1.5, alignment = "center" })
  local r = { name = name, x = x, y = y, what = what, result = "—" }
  rings[#rings + 1] = r
  return r
end
local function nearest_ring(p, within)
  local best, bd
  for _, r in ipairs(rings) do
    local d = dist(p, { r.x, r.y })
    if d <= (within or 5) and (not bd or d < bd) then best, bd = r, d end
  end
  return best
end
local function mark_prepared(ents) for _, e in ipairs(ents) do if e and e.valid and e.unit_number then state.prepared[e.unit_number] = true end end end

local function count(name)
  local n = 0
  local main = player.get_main_inventory()
  if main then n = main.get_item_count(name) end
  local cs = player.cursor_stack
  if cs and cs.valid_for_read and cs.name == name then n = n + cs.count end
  return n
end
local function counts() return { rail = count("rail"), ramp = count("rail-ramp"), support = count("rail-support") } end

local MESSAGES = { "must be built on a designated position under bridge", "Too far from ramp or rail support",
  "Can't build here / no room", "Can't reach" }

-- A bridge from a ramp, no supports: east; a lane change (curve, half-diagonals, curve); east; a 45° turn; a
-- diagonal; another 45° turn; north.
local function bridge(o)
  local ramp = first("rail-ramp", o.x, o.y, 4)
  local low = new_chain(ramp, -1, 0); path(low, { { "straight", 4 } })
  local high = new_chain(ramp, 1, 0)
  path(high, { { "straight", 14 }, { "left", 1 }, { "straight", 3 }, { "right", 1 }, { "straight", 4 },
    { "left", 2 }, { "straight", 6 }, { "left", 2 }, { "straight", 6 } })
  return ramp, low, high
end

local A_B = { ["elevated-curved-rail-a"] = "a", ["elevated-curved-rail-b"] = "b" }

-- The four spots on parity nearest a joint (not the joint itself): for an even heading, the parity of its
-- direction mod 8; for an odd heading, that of either neighbour direction.
local function parity_spots(j, n)
  local dirs = j.direction % 2 == 0 and { j.direction % 8 } or { (j.direction - 1) % 8, (j.direction + 1) % 8 }
  local cands = {}
  for dx = -3, 3 do
    for dy = -3, 3 do
      local p = { x = math.floor(j.position.x) + dx, y = math.floor(j.position.y) + dy }
      local d = dist(p, j.position)
      if d > 0.01 then
        for _, sd in ipairs(dirs) do
          if parity_fits(p, sd) then cands[#cands + 1] = { p = p, d = d, dir = sd }; break end
        end
      end
    end
  end
  table.sort(cands, function(a, b)
    if math.abs(a.d - b.d) > 1e-6 then return a.d < b.d end
    if a.p.y ~= b.p.y then return a.p.y < b.p.y end
    return a.p.x < b.p.x
  end)
  local out = {}
  for i = 1, math.min(n, #cands) do out[i] = cands[i] end
  return out
end

-- Small prepared tracks, each on supports at its straight ends, holding one kind of joint. find(chain) returns
-- the index of the joint to mark. All east-west straights stand at odd x, odd y.
local JOINT_TRACKS = {
  { id = "AA", what = "an S-bend's curve-A/curve-A joint", at = { -29, 33 },
    steps = { { "straight", 3 }, { "left", 1 }, { "right", 1 }, { "straight", 3 } },
    find = function(ch) for k = 1, #ch.rails - 1 do if ch.rails[k].name == "elevated-curved-rail-a" and ch.rails[k + 1].name == "elevated-curved-rail-a" then return k end end end },
  { id = "BB", what = "a curve-B/curve-B joint", at = { 11, 53 },
    steps = { { "straight", 3 }, { "left", 4 }, { "straight", 3 } },
    find = function(ch) for k = 1, #ch.rails - 1 do if ch.rails[k].name == "elevated-curved-rail-b" and ch.rails[k + 1].name == "elevated-curved-rail-b" then return k end end end },
  { id = "HH", what = "a half-diagonal/half-diagonal joint", at = { 51, 33 },
    steps = { { "straight", 3 }, { "left", 1 }, { "straight", 2 }, { "right", 1 }, { "straight", 3 } },
    find = function(ch) for k = 1, #ch.rails - 1 do if ch.rails[k].name == "elevated-half-diagonal-rail" and ch.rails[k + 1].name == "elevated-half-diagonal-rail" then return k end end end },
  { id = "SW", what = "a switch (three pieces meet)", at = { -29, 63 },
    steps = { { "straight", 7 } }, switch_at = 4, branch = { { "left", 2 } },
    find = function(ch, t) return t.switch_at end },
}

local function joint_tracks(ents)
  for _, t in ipairs(JOINT_TRACKS) do
    local ok, err = pcall(function()
      local ch = new_chain(first("elevated-straight-rail", t.at[1], t.at[2], 4), 1, 0)
      path(ch, t.steps)
      local chains = { ch }
      if t.switch_at then
        local b = branch(ch, t.switch_at)
        path(b, t.branch)
        chains[2] = b
      end
      local k = t.find(ch, t)
      if not k then error("no " .. t.id .. " joint") end
      local j = ch.joints[k]
      -- supports on the straight joints at both ends, away from the marked joint
      local sup = { support_at(ch.joints[2], "support-spots " .. t.id), support_at(ch.joints[#ch.joints - 1], "support-spots " .. t.id) }
      for _, c in ipairs(chains) do for _, jj in ipairs(c.joints) do state.joints[#state.joints + 1] = jj end end
      for _, e in ipairs(all_in(chains, sup)) do ents[#ents + 1] = e end
      rendering.draw_circle({ color = CYAN, radius = 0.15, filled = true, target = j.position, surface = surface })
      log("JOINT " .. json({ id = t.id, what = t.what, position = j.position, direction = j.direction }))
      for i, s in ipairs(parity_spots(j, 4)) do
        ring(t.id .. i, s.p.x, s.p.y, string.format("%s at (%.1f, %.1f) heading %d: spot on parity for direction %d, %.2f off",
          t.what, j.position.x, j.position.y, j.direction, s.dir, s.d), true)
      end
    end)
    if not ok then log("ERR joint track " .. t.id .. " " .. tostring(err)) end
  end
end

CASES["support-spots"] = {
  title = "Rail supports by hand: where they land",
  tests = "Where a Rail support in hand lands (position, direction) near elevated track and on open ground, or whether it is refused.",
  steps = {
    "1. Take Rail supports (in your inventory, and the chests by the spawn).",
    "2. For each gold ring in turn: put the cursor on the ring and left-click once. The small rings beside the",
    "   prepared tracks to the south (AA, BB, HH, SW) are the four spots on parity next to each joint (the cyan dot).",
    "3. If nothing is built, press that ring's Refused button. To note the game's message first, type it in the box",
    "   (or press the message button that matches) before pressing Refused.",
    "4. If a support lands where you didn't want it, remove it (right button) before the next ring.",
    "5. Close the game when every ring has a result.",
  },
  expect = "Hypothesis: within 3 tiles of a joint it lands on the joint, facing along the track (direction mod 8), "
    .. "on its direction's parity (0: odd x, even y; 4: even, odd; 2/6: odd, odd). At an odd-heading curve joint the "
    .. "user's Raised 90 pair stood one tile off it, facing 0. Open ground: probably allowed.",
  refused = true,
  items = { { "rail-support", 50 } },
  stock = { "rail-support", "rail" },
  area = { -40, -70, 110, 80 },
  spawn = { 20, 10 },
  setup = function()
    local ramp, low, high = bridge({ x = 0, y = 1 })
    local ents = all_in({ low, high }, { ramp })
    for _, j in ipairs(high.joints) do state.joints[#state.joints + 1] = j end
    local J, Rr = high.joints, high.rails
    -- joint k lies between rails[k] and rails[k + 1]
    local ab, hd_joint, hd_piece, diag_joint, diag_piece = {}, nil, nil, nil, nil
    for k = 1, #Rr - 1 do
      local a, b = Rr[k].name, Rr[k + 1].name
      if A_B[a] and A_B[b] and A_B[a] ~= A_B[b] then ab[#ab + 1] = k end
      if not hd_joint and a == "elevated-half-diagonal-rail" and b == a then hd_joint = k; hd_piece = k + 2 end
      if not diag_joint and A_B[a] and b == "elevated-straight-rail" and Rr[k + 1].direction % 4 == 2 then diag_joint = k; diag_piece = k + 3 end
    end
    ring("A", 0, 17, "open ground, no track")
    ring("B", J[4].position.x, J[4].position.y, "on a joint (straight, heading " .. J[4].direction .. ")")
    ring("C", J[8].position.x + 0.7, J[8].position.y + 0.6, "near a joint (0.7 along, 0.6 across)")
    local m = Rr[13].position
    ring("M", m.x, m.y, "under a straight piece's middle")
    if hd_joint then local j = J[hd_joint]; ring("H", j.position.x, j.position.y, "a half-diagonal joint, heading " .. j.direction) end
    if hd_piece and Rr[hd_piece] and Rr[hd_piece].name == "elevated-half-diagonal-rail" then
      local p = Rr[hd_piece].position; ring("HM", p.x, p.y, "under a half-diagonal piece's middle")
    end
    if #ab >= 2 then local j = J[ab[#ab - 1]]; ring("J1", j.position.x, j.position.y, "a curve-A/curve-B joint, heading " .. j.direction) end
    if diag_joint then local j = J[diag_joint]; ring("K", j.position.x, j.position.y, "the curve-to-diagonal joint, heading " .. j.direction) end
    if diag_piece and Rr[diag_piece] then local p = Rr[diag_piece].position; ring("D", p.x, p.y, "under a diagonal piece's middle") end
    if ab[#ab] then local j = J[ab[#ab]]; ring("J2", j.position.x, j.position.y, "the next curve-A/curve-B joint, heading " .. j.direction) end
    joint_tracks(ents)
    mark_prepared(ents)
    state.area = { { -40, -70 }, { 110, 80 } }
  end,
  built = function(e, name)
    if name ~= "rail-support" then return nil end
    local p = P(e.position)
    local best, bd, bk
    for k, j in ipairs(state.joints) do local d = dist(p, j.position); if not bd or d < bd then best, bd, bk = j, d, k end end
    log("SUPPORT " .. json({ ghost = e.name == "entity-ghost", position = p, direction = e.direction,
      parity_fits = parity_fits(p, e.direction), nearest_joint = best and { index = bk, position = best.position,
        direction = best.direction, distance = r3(bd) } }))
    return string.format("at (%.2f, %.2f), direction %d; nearest joint (%.1f, %.1f) heading %d, %.2f away; parity %s",
      p.x, p.y, e.direction, best and best.position.x or 0, best and best.position.y or 0, best and best.direction or -1,
      bd or -1, parity_fits(p, e.direction) and "fits" or "does NOT fit")
  end,
}

-- The planner drags. start "ramp": a ramp, its top end the start; "end": the ramp, 5 elevated pieces and a
-- support on the last joint, the open end the start. rings: offsets from the start end, in click order.
local function plan_case(t)
  return {
    title = t.title, tests = t.tests, steps = t.steps, expect = t.expect,
    done = true,
    items = { { "rail", 1000 }, { "rail-ramp", 10 }, { "rail-support", 100 } },
    area = { -40, -70, 110, 40 },
    spawn = { 10, 6 },
    setup = function()
      local ramp = first("rail-ramp", 0, 1, 4)
      local low = new_chain(ramp, -1, 0); path(low, { { "straight", 4 } })
      local high = new_chain(ramp, 1, 0)
      local ents = all_in({ low }, { ramp })
      if t.start == "end" then
        path(high, { { "straight", 5 } })
        ents[#ents + 1] = support_at(high.joints[#high.joints], "plan start")
        for k = 2, #high.rails do ents[#ents + 1] = high.rails[k] end
      end
      mark_prepared(ents)
      local E = high.joints[#high.joints].position
      ring("start", E.x, E.y, "the start: the end to click first", false, 3)
      for i, r in ipairs(t.rings) do
        ring(tostring(i), E.x + r[1], E.y + r[2], "click " .. i .. (r[3] and " (ground)" or ""), false, (not r[3]) and 3 or nil)
      end
      state.area = { { -40, -70 }, { 110, 40 } }
    end,
  }
end

local function plan_steps(extra)
  local s = {
    "1. Your inventory has rail, rail ramps and rail supports, and there are no chests: the counts before and after are recorded.",
    "2. Take Rail. (G changes where a plan ends, ground or elevated, once a plan shows; the game has no status line.)",
    "3. Hover the 'start' ring: yellow arrowheads show on the track's end. Left-click the one pointing away from the track.",
  }
  for _, x in ipairs(extra) do s[#s + 1] = x end
  s[#s + 1] = "Then press Esc (or Q) to stop planning, and press Done on this panel. Then close the game."
  return s
end

CASES["plan-ramp"] = plan_case({ title = "Planner: 60 tiles straight from a ramp", start = "ramp",
  tests = "Where the planner puts supports on a 60-tile elevated run from a ramp's top, laid in three clicks.",
  steps = plan_steps({ "4. Left-click ring 1, then ring 2, then ring 3 (each within the planner's reach)." }),
  expect = "First guess: a support every 20 tiles along, the first where the ramp's reach (9) runs out.",
  rings = { { 20, 0 }, { 40, 0 }, { 60, 0 } } })
CASES["plan-end"] = plan_case({ title = "Planner: 60 tiles straight from the end of elevated track", start = "end",
  tests = "Where the planner puts supports on a 60-tile run from the supported end of elevated track.",
  steps = plan_steps({ "4. Left-click ring 1, then ring 2, then ring 3." }),
  expect = "First guess: a support every 20 tiles along, counting from the existing support at the start.",
  rings = { { 20, 0 }, { 40, 0 }, { 60, 0 } } })
CASES["plan-turn"] = plan_case({ title = "Planner: a 90° turn on elevated track", start = "end",
  tests = "Where the planner puts supports round a 90° turn (east, then north).",
  steps = plan_steps({ "4. Left-click ring 1 (straight on), then ring 2 (the track should now head north), then ring 3.",
    "   If the plan won't turn north at ring 2, write in the box what it did and press Save note." }),
  expect = "Unknown: supports at joints, perhaps closer together round the curve (8 to 18 in Raised 90).",
  rings = { { 12, 0 }, { 26, -14 }, { 26, -34 } } })
CASES["plan-diagonal"] = plan_case({ title = "Planner: a diagonal elevated run", start = "end",
  tests = "Where the planner puts supports along a diagonal run (east, then north-east).",
  steps = plan_steps({ "4. Left-click ring 1, ring 2 and ring 3 in turn (the run should go north-east)." }),
  expect = "Unknown: supports on diagonal joints, facing 2 or 6.",
  rings = { { 14, -14 }, { 28, -28 }, { 42, -42 } } })
CASES["plan-down"] = plan_case({ title = "Planner: an elevated run that ends on the ground", start = "end",
  tests = "Where the planner puts supports and the ramp down when a plan goes from elevated to the ground.",
  steps = plan_steps({ "4. Left-click ring 1 (still elevated).",
    "5. Hover ring 2: if the planned path stays elevated, press G until it comes down to the ground. Left-click ring 2, then ring 3." }),
  expect = "A ramp down in the path; supports only on the elevated part.",
  rings = { { 20, 0 }, { 40, 0, "ground" }, { 60, 0, "ground" } } })
CASES["plan-ghost"] = plan_case({ title = "Planner: the ramp run again as ghosts (Shift)", start = "ramp",
  tests = "Whether a plan placed as ghosts (Shift+click) gets support ghosts, and where.",
  steps = plan_steps({ "4. Shift+left-click ring 1, then ring 2, then ring 3 (Shift each time: ghosts)." }),
  expect = "Unknown: ghost supports where plan-ramp put real ones, or none.",
  rings = { { 20, 0 }, { 40, 0 }, { 60, 0 } } })

-- Shift+R while planning, from identical starts: one east-facing elevated stub per row, each with its own count of
-- presses. The turn lasts only while Shift is held, and a Shift+click places the plan as ghosts (the user found).
local ROTATE_PRESSES = { 0, 1, 2, 3, 4, 8 }
CASES["plan-rotate"] = {
  title = "Planner: Shift+R from identical starts",
  tests = "How far each Shift+R press turns the plan's end piece, from the same start every time (an elevated stub "
    .. "facing east, its end 16 tiles short of the target ring), and how many presses go round once.",
  steps = {
    "1. Take Rail (G until the layer is elevated). The rows run south, one per stub; pan down to the next row.",
    "2. For each row in turn: click the arrowhead on the stub's end (ring S) to start planning. Put the cursor on",
    "   ring T and keep it still. Hold Shift, press R the number of times ring T's label says, and keep holding",
    "   Shift while you left-click (the plan lands as ghosts). Let go, press Esc.",
    "3. The last row (ring C): start planning, hold Shift, press R again and again until the end piece is back where",
    "   it started. Type the count in the box, press Save note. Don't click. Then close the game.",
  },
  expect = "Rings 1 and 2 of the first run: one press is one 22.5° step anticlockwise (east to 3, then 2).",
  done = true,
  items = { { "rail", 1000 }, { "rail-support", 100 } },
  area = { -40, -30, 130, 240 },
  spawn = { 6, 6 },
  setup = function()
    local ents = {}
    local rows = {}
    for k, n in ipairs(ROTATE_PRESSES) do rows[#rows + 1] = { n = n, label = n .. "x" } end
    rows[#rows + 1] = { n = nil, label = "C" }
    for k, row in ipairs(rows) do
      local y = 1 + (k - 1) * 32
      local ch = new_chain(first("elevated-straight-rail", -1, y, 4), 1, 0)
      path(ch, { { "straight", 3 } })
      local sup = support_at(ch.joints[#ch.joints], "plan-rotate")
      for _, e in ipairs(all_in({ ch }, { sup })) do ents[#ents + 1] = e end
      local E = ch.joints[#ch.joints].position
      ring("S" .. k, E.x, E.y, "row " .. k .. ": the start", false, 3)
      if row.n then
        ring("T" .. row.n .. "x", E.x + 16, E.y, string.format("row %d: Shift+R %d times, Shift+click", k, row.n), false, 3)
      else
        ring("C", E.x + 16, E.y, "row " .. k .. ": count Shift+R presses for a full turn; don't click", false, 3)
      end
    end
    mark_prepared(ents)
    state.area = { { -40, -30 }, { 130, 240 } }
  end,
}

local LAYER_CHOICES = { "ground", "elevated", "both", "none" }
local HIGHLIGHT = { "the elevated piece", "the support", "ground track", "nothing" }
CASES["two-layers"] = {
  title = "Two layers in hand: elevated track over ground track",
  tests = "Which layer the hand works on where elevated track crosses ground track, with rail, a signal and a ramp in "
    .. "hand; and where an elevated piece's and a diagonal support's selection boxes stand.",
  steps = {
    "1. Take Rail. Hover ring X: answer Q1 (no plan is showing yet; G changes where a plan ends).",
    "2. Press G once. Hover ring X again: answer Q2. Type in the box whatever showed that G was pressed, if anything, and press Save note.",
    "3. With the layer elevated, left-click ring O once (open ground). Answer Q3.",
    "4. Take a Rail signal. Hover near ring X: answer Q4. Left-click once beside the crossing, where its marks show.",
    "5. Take a Rail ramp. Hover ring E (the end of the ground track): answer Q5, then left-click once.",
    "6. Empty hand (Q). Hover ring D (3 tiles above an elevated piece, where it is drawn): Q6. Ring F (its foot): Q7.",
    "7. Hover the support turned to 2 (ring S, its foot) and ring SU (3 tiles above it): Q8 and Q9.",
    "8. Hold the right button over ring D until something is mined (or nothing), then over F, then SU, then S.",
    "9. Close the game.",
  },
  expect = "Spec: the elevated track wins (selection_priority 55 against 45) for arrowheads, the right button and Q; "
    .. "signals take elevated spots first; selection boxes stand 3 tiles up, where the piece and the support's top are drawn.",
  log_selected = true,
  items = { { "rail", 200 }, { "rail-signal", 20 }, { "rail-chain-signal", 20 }, { "rail-ramp", 5 }, { "rail-support", 20 } },
  stock = { "rail", "rail-signal", "rail-chain-signal", "rail-ramp", "rail-support" },
  area = { -70, -50, 60, 50 },
  spawn = { 10, 8 },
  questions = {
    { id = "Q1", text = "Rail in hand, over X: arrowheads show on", choices = LAYER_CHOICES },
    { id = "Q2", text = "Rail in hand, after one G, over X: arrowheads show on", choices = LAYER_CHOICES },
    { id = "Q3", text = "Click at O with the layer elevated", choices = { "built an elevated piece", "built a ground piece", "refused (message in box)", "nothing" } },
    { id = "Q4", text = "Signal in hand near X: its marks show on", choices = LAYER_CHOICES },
    { id = "Q5", text = "Rail ramp in hand over E", choices = { "plans like rail", "snaps onto the end", "places alone", "refused" } },
    { id = "Q6", text = "Empty hand over D (the drawn deck): highlighted", choices = HIGHLIGHT },
    { id = "Q7", text = "Empty hand over F (the piece's foot): highlighted", choices = HIGHLIGHT },
    { id = "Q8", text = "Empty hand over S (the support's foot): highlighted", choices = HIGHLIGHT },
    { id = "Q9", text = "Empty hand over SU (3 tiles above the support): highlighted", choices = HIGHLIGHT },
  },
  setup = function()
    local g = new_chain(first("straight-rail", -39, 1, 4), 1, 0); path(g, { { "straight", 40 } })
    local gstart = end_toward(g.rails[1], -1, 0).location.position
    local ramp = first("rail-ramp", 1, 30, 0)
    local up = new_chain(ramp, 0, -1); path(up, { { "straight", 24 } })
    local ents = all_in({ g, up }, { ramp })
    for k, j in ipairs(up.joints) do
      if k % 5 == 0 and math.abs(j.position.y - 1) > 4 then ents[#ents + 1] = support_at(j, "two-layers") end
    end
    -- a diagonal elevated run away from the rest, with a support turned to 2 on its middle joint
    local d = new_chain(first("elevated-straight-rail", -40, -20, 2), 1, -1); path(d, { { "straight", 4 } })
    local ds = support_at(d.joints[3], "two-layers diagonal")
    for _, e in ipairs(all_in({ d }, { ds })) do ents[#ents + 1] = e end
    mark_prepared(ents)
    ring("X", up.rails[2].position.x, 1, "the crossing")
    ring("O", -20, 20, "open ground")
    ring("E", gstart.x, gstart.y, "the west end of the ground track")
    local piece
    for k = 2, #up.rails do if up.rails[k].position.y < -10 then piece = up.rails[k]; break end end
    if piece then
      ring("D", piece.position.x, piece.position.y - 3, "3 tiles above an elevated piece: its drawn deck")
      ring("F", piece.position.x, piece.position.y, "the same piece's position: its foot")
    end
    ring("S", ds.position.x, ds.position.y, "a support turned to " .. ds.direction .. ": its foot")
    ring("SU", ds.position.x, ds.position.y - 3, "3 tiles above that support")
    state.area = { { -70, -50 }, { 60, 50 } }
  end,
  built = function(e, name)
    local t = string.format("%s at (%.2f, %.2f), direction %d", name, e.position.x, e.position.y, e.direction)
    if e.type == "rail-signal" or e.type == "rail-chain-signal" then t = t .. ", layer " .. layer_name(e.rail_layer) end
    return t
  end,
}

-- ---- The panel ----

local function msg_field()
  local f = player.gui.left.bpd_elev
  return f and f.bpd_scroll and f.bpd_scroll.bpd_msg_row and f.bpd_scroll.bpd_msg_row.bpd_msg
end
local function message_text() local tf = msg_field(); return tf and tf.text or "" end

local function panel()
  local c = CASES[CASE]
  local root = player.gui.left
  local saved = message_text()
  if root.bpd_elev then root.bpd_elev.destroy() end
  local f = root.add({ type = "frame", name = "bpd_elev", direction = "vertical", caption = "Test: " .. c.title })
  f.style.maximal_width = 700
  local s = f.add({ type = "scroll-pane", name = "bpd_scroll", direction = "vertical" })
  s.style.maximal_height = 900
  local function line(parent, t, bold, color)
    local l = parent.add({ type = "label", caption = t })
    l.style.single_line = false
    l.style.maximal_width = 560
    if bold then l.style.font = "default-bold" end
    if color then l.style.font_color = color end
    return l
  end
  line(s, "What it tests", true); line(s, c.tests)
  line(s, "Steps", true); for _, st in ipairs(c.steps) do line(s, st) end
  line(s, "Expected", true); line(s, c.expect)
  if c.questions then
    line(s, "Questions (press your answer)", true)
    for _, q in ipairs(c.questions) do
      line(s, q.id .. ". " .. q.text .. (answers[q.id] and (":  " .. answers[q.id]) or ""), false, answers[q.id] and BLUE or nil)
      local row = s.add({ type = "flow", direction = "horizontal" })
      for _, ch in ipairs(q.choices) do row.add({ type = "button", caption = ch, tags = { action = "answer", q = q.id, choice = ch } }) end
    end
  end
  line(s, "Rings and results (recorded automatically)", true)
  for _, r in ipairs(rings) do
    local row = s.add({ type = "flow", direction = "horizontal" })
    line(row, r.name .. " (" .. r.what .. "): " .. r.result, false, r.result == "—" and nil or BLUE)
    if c.refused then row.add({ type = "button", caption = "Refused", tags = { action = "refused", ring = r.name } }) end
  end
  if c.refused then
    line(s, "The game's message (a button fills the box):")
    for _, m in ipairs(MESSAGES) do s.add({ type = "button", caption = m, tags = { action = "fill", text = m } }) end
  end
  local mrow = s.add({ type = "flow", name = "bpd_msg_row", direction = "horizontal" })
  local tf = mrow.add({ type = "textfield", name = "bpd_msg", text = saved })
  tf.style.width = 420
  mrow.add({ type = "button", caption = "Save note", tags = { action = "note" } })
  if c.done then
    local d = s.add({ type = "button", caption = "Done: export what was built", tags = { action = "done" } })
    d.style.font = "default-bold"
  end
  line(s, "Results: script-output\\bpd-m5-elevated\\" .. CASE .. ".txt")
end

local function export_built()
  local area = state.area
  local found = {}
  for _, e in ipairs(surface.find_entities_filtered({ area = area, type = RAIL_TYPES })) do found[#found + 1] = e end
  for _, e in ipairs(surface.find_entities_filtered({ area = area, ghost_type = RAIL_TYPES })) do found[#found + 1] = e end
  table.sort(found, function(a, b) return (a.unit_number or 0) < (b.unit_number or 0) end)
  local n, supports, ghost_supports = 0, 0, 0
  for _, e in ipairs(found) do
    n = n + 1
    local ghost = e.name == "entity-ghost"
    local name = ghost and e.ghost_name or e.name
    if name == "rail-support" and not state.prepared[e.unit_number] then
      if ghost then ghost_supports = ghost_supports + 1 else supports = supports + 1 end
    end
    log("BUILT " .. json({ order = n, unit_number = e.unit_number, name = name, ghost = ghost,
      prepared = state.prepared[e.unit_number] or false, position = P(e.position), direction = e.direction }))
  end
  local now = counts()
  log("SUMMARY " .. json({ before = state.counts0, after = now,
    used = { rail = state.counts0.rail - now.rail, ramp = state.counts0.ramp - now.ramp, support = state.counts0.support - now.support },
    new_supports_on_map = supports, support_ghosts = ghost_supports }))
  try("export blueprint", function()
    local stack = scratch[1]
    stack.set_stack({ name = "blueprint" })
    stack.create_blueprint({ surface = surface, force = "player", area = area, always_include_tiles = false })
    if stack.is_blueprint_setup() then log("BP " .. CASE .. " " .. stack.export_stack()) end
  end)
  player.print("Exported " .. n .. " rail entities to script-output\\bpd-m5-elevated\\" .. CASE .. ".txt")
end

-- ---- Events (the cases by the user) ----

script.on_event(defines.events.on_pre_build, function(event)
  if not attended then return end
  local cs = player.cursor_stack
  local item = cs and cs.valid_for_read and cs.name or nil
  local p = P(event.position)
  log("PRE " .. json({ tick = event.tick, position = p, direction = event.direction, item = item, build_mode = event.build_mode }))
  state.pending[#state.pending + 1] = { tick = event.tick, position = p, item = item, built = false }
end)

script.on_event(defines.events.on_built_entity, function(event)
  if not attended then return end
  local e = event.entity
  if not (e and e.valid) then return end
  local c = CASES[CASE]
  local ghost = e.name == "entity-ghost"
  local name = ghost and e.ghost_name or e.name
  state.order = state.order + 1
  local click
  for _, pb in ipairs(state.pending) do if pb.tick == event.tick then pb.built = true; click = click or pb.position end end
  -- the ring: nearest the click when there was a pre-build this tick, else nearest where it landed
  local r = nearest_ring(click or e.position, click and 3 or 6)
  local t = { order = state.order, tick = event.tick, unit_number = e.unit_number, name = name, ghost = ghost,
    position = P(e.position), direction = e.direction, click = click, ring = r and r.name, left = counts() }
  if e.type == "rail-signal" or e.type == "rail-chain-signal" then t.rail_layer = layer_name(e.rail_layer) end
  log("EVENT " .. json(t))
  if c.built then
    local ok, text = pcall(c.built, e, name)
    if not ok then text = "error " .. tostring(text) end
    if text and r then r.result = (ghost and "ghost " or "") .. text end
  elseif r then
    -- cases without their own reading (the planner's): show that the click was recorded
    r.n = (r.n or 0) + 1
    r.result = string.format("recorded: %d built%s (last %s)", r.n, ghost and " as ghosts" or "", name)
  end
  panel()
end)

script.on_event(defines.events.on_selected_entity_changed, function()
  if not (attended and CASES[CASE].log_selected) then return end
  local s = player.selected
  log("SELECTED " .. json(s and { name = s.name, position = P(s.position), direction = s.direction } or { name = "nothing" }))
end)

script.on_event(defines.events.on_player_mined_entity, function(event)
  if not attended then return end
  local e = event.entity
  log("MINED " .. json({ name = e.name, position = P(e.position), direction = e.direction }))
  if CASE == "two-layers" then
    local r = nearest_ring(e.position, 4)
    if r then r.result = "mined " .. e.name .. string.format(" at (%.1f, %.1f)", e.position.x, e.position.y) end
  end
  panel()
end)

script.on_event(defines.events.on_player_cursor_stack_changed, function()
  if not attended then return end
  local cs = player.cursor_stack
  local item = cs and cs.valid_for_read and cs.name or "empty"
  if item ~= state.last_cursor then state.last_cursor = item; log("CURSOR " .. item) end
end)

script.on_event(defines.events.on_gui_click, function(event)
  if not attended then return end
  local el = event.element
  local tags = el and el.valid and el.tags
  if not (tags and tags.action) then return end
  if tags.action == "answer" then
    answers[tags.q] = tags.choice
    log("ANSWER " .. json({ question = tags.q, choice = tags.choice, note = message_text() }))
  elseif tags.action == "refused" then
    local msg = message_text()
    for _, r in ipairs(rings) do if r.name == tags.ring then r.result = "REFUSED: " .. (msg ~= "" and msg or "(no message noted)") end end
    log("REFUSED " .. json({ ring = tags.ring, message = msg }))
  elseif tags.action == "fill" then
    local tf = msg_field()
    if tf then tf.text = tags.text end
    return
  elseif tags.action == "note" then
    log("NOTE " .. json({ text = message_text() }))
  elseif tags.action == "done" then
    try("done", export_built)
  end
  panel()
end)

-- ---- Start ----

local function prepare_world()
  player = game.players[1]
  surface = game.surfaces.nauvis
  GROUND, ELEVATED = defines.rail_layer.ground, defines.rail_layer.elevated
  scratch = game.create_inventory(1)
  local force = game.forces.player
  force.research_all_technologies()
  force.rail_planner_allow_elevated_rails = true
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
end

local function clear_enemies()
  for _, e in pairs(surface.find_entities_filtered({ force = "enemy" })) do if e.valid then e.destroy() end end
end

local function start_attended(c)
  local a = c.area
  ground(a[1], a[2], a[3], a[4])
  clear_enemies()
  local ok, err = pcall(c.setup)
  if not ok then game.print("Setup: " .. tostring(err)); log("ERR setup " .. tostring(err)) end
  for k, name in ipairs(c.stock or {}) do
    try("stock " .. name, function()
      local chest = create({ name = "infinity-chest", position = { c.spawn[1] - 6 + (k - 1) * 2, c.spawn[2] + 6 } })
      chest.set_infinity_container_filter(1, { name = name, count = prototypes.item[name].stack_size, mode = "exactly" })
      state.prepared[chest.unit_number] = true
    end)
  end
  if not player.character then player.create_character() end
  player.teleport(c.spawn, surface)
  try("reach bonus", function()
    player.character_build_distance_bonus = 100
    player.character_reach_distance_bonus = 100
  end)
  local main = player.get_main_inventory()
  if main then for _, it in ipairs(c.items or {}) do main.insert({ name = it[1], count = it[2] }) end end
  state.counts0 = counts()
  game.forces.player.chart(surface, { { a[1] - 20, a[2] - 20 }, { a[3] + 20, a[4] + 20 } })
  log("CASE " .. CASE .. " " .. json({ items = state.counts0, rings = rings }))
  panel()
end

local unattended_at

script.on_event(defines.events.on_tick, function(event)
  local t = event.tick
  if t == 30 then
    prepare_world()
    local u = UNATTENDED[CASE]
    if u then
      try("god", function() player.set_controller({ type = defines.controllers.god }) end)
      player.teleport({ -400, -400 }, surface)
      local a = u.area
      ground(a[1], a[2], a[3], a[4])
      clear_enemies()
      log("CASE " .. CASE)
      try(CASE, u.run)
      flush()
      unattended_at = t
    elseif CASES[CASE] then
      attended = true
      start_attended(CASES[CASE])
    else
      game.print("Unknown case " .. tostring(CASE))
    end
  elseif unattended_at then
    if t == unattended_at + 30 then
      take_shots()
      flush()
    elseif t == unattended_at + 330 then
      flush()
      helpers.write_file(OUT .. CASE .. ".done", "done\n", false)
      unattended_at = nil
    end
  elseif attended and #state.pending > 0 then
    -- a pre-build with no build in its tick: probably refused (only if the game raises on_pre_build for one)
    local keep, changed = {}, false
    for _, pb in ipairs(state.pending) do
      if pb.tick < t then
        if not pb.built then
          log("NOTHING " .. json({ tick = pb.tick, position = pb.position, item = pb.item }))
          local r = nearest_ring(pb.position, 3)
          if r and r.result == "—" then
            r.result = string.format("nothing built (refused?) at (%.1f, %.1f)", pb.position.x, pb.position.y)
            changed = true
          end
        end
      else keep[#keep + 1] = pb end
    end
    state.pending = keep
    if changed then panel() end
  end
end)
