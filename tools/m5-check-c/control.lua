-- Blueprint Designer, the M5 stage C check (development use only; docs/m5-plan.md section 6, "Stage C check").
-- Unattended: builds each blueprint of check.lua (made by make.py from the user's library) entity by entity at its
-- own positions plus an even offset, connects its wires, lays its tiles, and takes a screenshot of each view at
-- 32 px a tile, the designer's canvas size. Writes script-output/bpd-m5-check-c/: results.txt, the shots, done.txt.

local OUT = "bpd-m5-check-c/"
local lines = {}
local function log(t) lines[#lines + 1] = t end
local function flush() helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end

local check = helpers.json_to_table(require("check"))
local surface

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

local function build(job)
  local xs, ys = {}, {}
  for _, e in ipairs(job.entities) do xs[#xs + 1] = e.position.x; ys[#ys + 1] = e.position.y end
  local left, right = math.floor(math.min(table.unpack(xs))) + job.dx - 24, math.ceil(math.max(table.unpack(xs))) + job.dx + 24
  local top, bottom = math.floor(math.min(table.unpack(ys))) + job.dy - 24, math.ceil(math.max(table.unpack(ys))) + job.dy + 24
  ground(left, top, right, bottom)
  if #job.tiles > 0 then
    local tiles = {}
    for _, t in ipairs(job.tiles) do tiles[#tiles + 1] = { name = t.name, position = { t.position.x + job.dx, t.position.y + job.dy } } end
    surface.set_tiles(tiles)
  end
  local made = {}
  local failed = 0
  -- rails first, so signals and stops find their track
  for pass = 1, 2 do
    for _, e in ipairs(job.entities) do
      local rail = e.name:find("rail", 1, true) and not e.name:find("signal", 1, true)
      if (pass == 1) == (rail and true or false) then
        local ok, made_or_err = pcall(surface.create_entity, {
          name = e.name, position = { e.position.x + job.dx, e.position.y + job.dy }, direction = e.direction or 0,
          force = "player", quality = e.quality, raise_built = false })
        if ok and made_or_err then made[e.entity_number] = made_or_err
        else
          failed = failed + 1
          log("ERR " .. job.name .. ": " .. e.name .. " at " .. e.position.x .. "," .. e.position.y .. ": " .. tostring(made_or_err))
        end
      end
    end
  end
  for _, w in ipairs(job.wires) do
    local a, b = made[w[1]], made[w[3]]
    if a and b then
      local ok, err = pcall(function()
        a.get_wire_connector(w[2], true).connect_to(b.get_wire_connector(w[4], true), false)
      end)
      if not ok then log("ERR " .. job.name .. ": wire " .. helpers.table_to_json(w) .. ": " .. tostring(err)) end
    end
  end
  log("BUILT " .. job.name .. ": " .. (#job.entities - failed) .. " of " .. #job.entities)
end

local function shots()
  for _, job in ipairs(check.jobs) do
    for _, v in ipairs(job.views) do
      game.take_screenshot({ surface = surface, position = { v.x, v.y }, zoom = 1, resolution = { check.width, check.height },
        path = OUT .. v.file, anti_alias = false, show_entity_info = false, daytime = 0 })
      log("SHOT " .. v.file)
    end
  end
end

script.on_init(function()
  surface = game.surfaces["nauvis"]
  surface.always_day = true
  for _, job in ipairs(check.jobs) do
    local ok, err = pcall(build, job)
    if not ok then log("ERR " .. job.name .. ": " .. tostring(err)) end
  end
  flush()
end)

-- A few ticks for signals to settle, then the shots; done.txt when the screenshots have had time to write.
script.on_nth_tick(60, function(event)
  if event.tick == 60 then
    shots()
    flush()
  elseif event.tick == 300 then
    helpers.write_file(OUT .. "done.txt", "done\n", false)
    script.on_nth_tick(60, nil)
  end
end)
