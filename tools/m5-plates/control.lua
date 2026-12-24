-- Blueprint Designer, the signal cable frames (development use only): m5-plan §6 C2, the rail_piece's slot rule.
-- Unattended: for every ground piece, direction and front extension (left, straight, right), a shot of the track
-- alone, then for each signal spot of the piece's ends and the extension's joint, one signal alone and a shot of it.
-- The difference of the two shots isolates that signal's drawing, so its cable frame can be matched.
-- Writes script-output/bpd-m5-plates/: results.txt (SIG lines), base-<cell>.png, sig-<cell>-<n>.png, done.txt.

local OUT = "bpd-m5-plates/"
local lines = {}
local surface
local function log(t) lines[#lines + 1] = t end
local function json(t) return helpers.table_to_json(t) end
local function flush() helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end

local FRONT, BACK = defines.rail_direction.front, defines.rail_direction.back
local STRAIGHTS = { ["straight-rail"] = true, ["half-diagonal-rail"] = true }
local CURVES = { ["curved-rail-a"] = true, ["curved-rail-b"] = true }
local SPOTS = { "in_signal_location", "out_signal_location", "alternative_in_signal_location", "alternative_out_signal_location" }

local function close(a, b) return math.abs(a.x - b.x) < 0.01 and math.abs(a.y - b.y) < 0.01 end
local function end_at(rail, p)
  for _, d in ipairs({ FRONT, BACK }) do
    local re = rail.get_rail_end(d)
    if close(re.location.position, p) then return re end
  end
end
local function heading(dir16) local a = dir16 * math.pi / 8 return math.sin(a), -math.cos(a) end
local function extension(re, kind)
  local here = re.location.position
  local hx, hy = heading(re.location.direction)
  local best, bestscore
  for _, x in ipairs(re.get_rail_extensions("rail")) do
    if x.goal.rail_layer == defines.rail_layer.ground then
      local gx, gy = x.goal.position.x - here.x, x.goal.position.y - here.y
      local cross = hx * gy - hy * gx
      local fits = (kind == "straight" and STRAIGHTS[x.name]) or (kind == "left" and CURVES[x.name] and cross < 0)
        or (kind == "right" and CURVES[x.name] and cross > 0)
      if fits then
        local score = kind == "straight" and math.abs(cross) / (math.sqrt(gx * gx + gy * gy) + 0.001) or 0
        if not bestscore or score < bestscore then best, bestscore = x, score end
      end
    end
  end
  if not best then error("no " .. kind .. " extension") end
  local rail = surface.create_entity({ name = best.name, position = best.position, direction = best.direction, force = "player" })
  return rail, end_at(rail, here)
end

local PIECES = {
  { "straight-rail", { 0, 2, 4, 6 } }, { "half-diagonal-rail", { 0, 2, 4, 6 } },
  { "curved-rail-a", { 0, 2, 4, 6, 8, 10, 12, 14 } }, { "curved-rail-b", { 0, 2, 4, 6, 8, 10, 12, 14 } },
}

-- The work list: each cell built, its spots listed; shots are taken a few ticks apart (one signal at a time).
local jobs = {}

local function shot(file, p)
  game.take_screenshot({ surface = surface, position = p, zoom = 2, resolution = { 384, 384 }, path = OUT .. file,
    anti_alias = false, show_entity_info = false })
end

local function build()
  local i = 0
  for _, pc in ipairs(PIECES) do
    for _, dir in ipairs(pc[2]) do
      for _, kind in ipairs({ "left", "straight", "right" }) do
        local cx, cy = (i % 8) * 16, math.floor(i / 8) * 16
        local ok, err = pcall(function()
          local base = surface.create_entity({ name = pc[1], position = { cx, cy }, direction = dir, force = "player" })
          local ext, joint = extension(base.get_rail_end(FRONT), kind)
          local cell = { i = i, piece = pc[1], direction = dir, kind = kind,
            base = { x = base.position.x, y = base.position.y }, extension = { name = ext.name, direction = ext.direction,
            x = ext.position.x, y = ext.position.y }, spots = {} }
          for _, pair in ipairs({ { base.get_rail_end(FRONT), "base-front" }, { base.get_rail_end(BACK), "base-back" }, { joint, "extension-joint" } }) do
            for _, k in ipairs(SPOTS) do
              local l = pair[1][k]
              if l then cell.spots[#cell.spots + 1] = { ["end"] = pair[2], kind = k, x = l.position.x, y = l.position.y, direction = l.direction } end
            end
          end
          jobs[#jobs + 1] = { kind = "base", cell = cell }
          for n, s in ipairs(cell.spots) do jobs[#jobs + 1] = { kind = "sig", cell = cell, n = n, spot = s } end
        end)
        if not ok then log("ERR cell " .. i .. " " .. tostring(err)) end
        i = i + 1
      end
    end
  end
end

local current
local function step()
  -- remove the last signal, then do the next job
  if current and current.valid then current.destroy() end
  current = nil
  local job = table.remove(jobs, 1)
  if not job then return true end
  if job.kind == "base" then
    shot("base-" .. job.cell.i .. ".png", { job.cell.base.x, job.cell.base.y })
    log("CELL " .. json({ i = job.cell.i, piece = job.cell.piece, direction = job.cell.direction, kind = job.cell.kind,
      base = job.cell.base, extension = job.cell.extension }))
  else
    local s = job.spot
    current = surface.create_entity({ name = "rail-signal", position = { s.x, s.y }, direction = s.direction, force = "player" })
    shot("sig-" .. job.cell.i .. "-" .. job.n .. ".png", { job.cell.base.x, job.cell.base.y })
    log("SIG " .. json({ cell = job.cell.i, n = job.n, spot = s, created = current ~= nil,
      at = current and { x = current.position.x, y = current.position.y } or nil }))
  end
  return false
end

script.on_event(defines.events.on_tick, function(event)
  local t = event.tick
  if t == 30 then
    surface = game.surfaces.nauvis
    surface.always_day = true
    surface.request_to_generate_chunks({ 64, 64 }, 4)
    surface.force_generate_chunk_requests()
    local area = { { -20, -20 }, { 150, 160 } }
    for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
    surface.destroy_decoratives({ area = area })
    local tiles = {}
    for x = -20, 149 do for y = -20, 159 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
    surface.set_tiles(tiles)
    build()
    flush()
  elseif t > 40 and t % 2 == 0 then
    if step() then
      flush()
      helpers.write_file(OUT .. "done.txt", "done\n", false)
      script.on_event(defines.events.on_tick, nil)
    end
  end
end)
