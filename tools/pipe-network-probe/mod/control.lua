-- Cyanotype, dev only: which fluid connections share a pipeline (docs/pipe-network.md). Run by run.ps1 on a new map in
-- benchmark mode. Each building with fluid boxes stands alone in a cell, once for each recipe with a fluid, with a pipe to
-- ground at each open connection. A pipe to ground opens one way only, so the plugs never join each other.
-- Writes script-output/bpd-pipe-probe/results.json: cells: {name, entities: {name, x, y, direction, recipe, fluids}}, each
-- fluid storage with its segment id, filter, merged box count and connections (flow, type, position, target). Only
-- documented API is used.
local out = { cells = {}, errors = {} }
local s
local SIZE, WIDE = 24, 20
local cells = {}

local function try(f, ...)
  local ok, r = pcall(f, ...)
  if ok then return r end
  return "ERR " .. tostring(r)
end

local function cell(name)
  local n = #cells
  local c = { name = name, x = (n % WIDE - WIDE / 2) * SIZE + 12, y = (math.floor(n / WIDE) - WIDE / 2) * SIZE + 12, entities = {} }
  cells[#cells + 1] = c
  return c
end

local function make(c, name, x, y, direction, recipe, extra)
  local t = { name = name, position = { c.x + x, c.y + y }, direction = direction or 0, force = "player" }
  for k, v in pairs(extra or {}) do t[k] = v end
  local ok, e = pcall(s.create_entity, t)
  if not ok or not e then out.errors[#out.errors + 1] = c.name .. ": no " .. name .. " " .. tostring(e); return nil end
  if recipe then
    local done, err = pcall(e.set_recipe, recipe)
    if not done then out.errors[#out.errors + 1] = c.name .. ": " .. tostring(err) end
  end
  c.entities[#c.entities + 1] = e
  return e
end

local function plug(c, e)
  for i = 1, e.fluids_count do
    local f = e.get_fluid_box_prototype(i) and e.get_fluid_filter(i)
    local with = f and f.name == "fusion-plasma" and "bpd-plasma-plug" or "pipe-to-ground"
    for _, p in pairs(e.get_fluid_box_pipe_connections(i) or {}) do
      if p.connection_type == "normal" then
        local dx, dy = p.position.x - p.target_position.x, p.position.y - p.target_position.y
        local d = math.abs(dx) > math.abs(dy) and (dx > 0 and 4 or 12) or (dy > 0 and 8 or 0)
        make(c, with, p.target_position.x - c.x, p.target_position.y - c.y, d)
      end
    end
  end
end

local function describe(e)
  local r = { name = e.name, x = e.position.x, y = e.position.y, direction = e.direction, fluids = {} }
  if e.name == "entity-ghost" then r.ghost = e.ghost_name end
  if e.type == "assembling-machine" then local q = e.get_recipe(); r.recipe = q and q.name end
  local n = try(function() return e.fluids_count end)
  if type(n) ~= "number" then r.error = n; return r end
  for i = 1, n do
    local f = { index = i, segment = try(function() return e.has_fluid_segment(i) and e.get_fluid_segment_id(i) or false end), connections = {} }
    f.filter = try(function() local x = e.get_fluid_filter(i); return x and x.name end)
    f.segment_filter = try(function() local x = e.has_fluid_segment(i) and e.get_fluid_segment_filter(i); return x and x.name end)
    f.fluid = try(function() local x = e.get_fluid(i); return x and x.name end)
    f.merged = try(function() local x = e.get_fluid_box_prototype(i); return x and (x.object_name and 1 or #x) end)
    local list = try(function() return e.get_fluid_box_pipe_connections(i) end)
    if type(list) == "table" then
      for _, p in pairs(list) do
        f.connections[#f.connections + 1] = { flow = p.flow_direction, type = p.connection_type, x = p.position.x, y = p.position.y,
          to = p.target and { p.target.name, p.target.position.x, p.target.position.y, p.target_fluidbox_index } }
      end
    else f.error = list end
    r.fluids[#r.fluids + 1] = f
  end
  return r
end

local function solo()
  local names = {}
  for name, p in pairs(prototypes.entity) do
    if #p.fluidbox_prototypes > 0 and p.type ~= "entity-ghost" then names[#names + 1] = name end
  end
  table.sort(names)
  for _, name in ipairs(names) do
    local p = prototypes.entity[name]
    if p.type == "assembling-machine" then
      for rn, r in pairs(prototypes.recipe) do
        local fluid = false
        for _, i in pairs(r.ingredients) do fluid = fluid or i.type == "fluid" end
        for _, i in pairs(r.products) do fluid = fluid or i.type == "fluid" end
        if fluid and not r.parameter and not rn:find("%-barrel$") and p.crafting_categories and (function()
          for cat in pairs(p.crafting_categories) do if r.has_category and r.has_category(cat) or (not r.has_category and r.category == cat) then return true end end
        end)() then
          local c = cell("solo " .. name .. " / " .. rn)
          local e = make(c, name, 0, 0, 0, rn)
          if e then plug(c, e) end
        end
      end
    else
      local c = cell("solo " .. name)
      local e = make(c, name, 0, 0, 0)
      if e then plug(c, e) end
    end
  end
end

local function extra()
  -- Pipes to ground: west one opens west (12), east one opens east (4), and what may lie between them.
  local function run(name, distance, between)
    local c = cell("underground " .. name)
    make(c, "pipe-to-ground", -5.5, 0.5, 12)
    if between then make(c, "pipe-to-ground", -2.5, 0.5, between) end
    make(c, "pipe-to-ground", -5.5 + distance, 0.5, 4)
  end
  run("10 apart", 10)
  run("11 apart", 11)
  run("12 apart", 12)
  run("between, same way as the west one", 8, 12)
  run("between, same way as the east one", 8, 4)
  run("between, lying across", 8, 0)
  -- What the ground between two ends is made of.
  for _, tile in ipairs({ "empty-space", "lava", "water", "landfill" }) do
    local c = cell("underground over " .. tile)
    make(c, "pipe-to-ground", -5.5, 0.5, 12)
    make(c, "pipe-to-ground", 2.5, 0.5, 4)
    s.set_tiles({ { name = tile, position = { c.x - 2, c.y } } })
  end
  local g = cell("fusion generators end to end")
  make(g, "fusion-generator", 0.5, 2.5, 0)
  make(g, "fusion-generator", -0.5, -2.5, 0)
  local h = cell("fusion generators side by side")
  make(h, "fusion-generator", -1.5, 0.5, 0)
  make(h, "fusion-generator", 1.5, 0.5, 0)
  local f = cell("fusion reactor and generator")
  make(f, "fusion-reactor", 0, 3, 0)
  make(f, "fusion-generator", -0.5, -2.5, 0)
  -- Buildings face to face.
  for _, d in ipairs({ -3, 3 }) do
    for _, recipe in ipairs({ "light-oil-cracking", "sulfuric-acid", "battery" }) do
      local c = cell("face to face " .. d .. " " .. recipe)
      make(c, "chemical-plant", 0.5, 0.5, 0, recipe)
      make(c, "chemical-plant", 0.5, 0.5 + d, 8, recipe)
      local c2 = cell("end to end " .. d .. " " .. recipe)
      make(c2, "chemical-plant", 0.5, 0.5, 0, recipe)
      make(c2, "chemical-plant", 0.5, 0.5 + d, 0, recipe)
    end
  end
  -- Two fluids meeting in one plant, set up as a player would by hand, by script and as ghosts.
  local function meet(name, how)
    local c = cell("meet " .. name)
    local first = make(c, "electromagnetic-plant", 0, 0, 0, "supercapacitor")
    local ends = {}
    for i = 1, first.fluids_count do for _, p in pairs(first.get_fluid_box_pipe_connections(i)) do ends[#ends + 1] = p.target_position end end
    first.destroy(); c.entities = {}
    for i, p in ipairs(ends) do
      local e = make(c, "storage-tank", (p.x - c.x) * 1.8, (p.y - c.y) * 1.8, 0)
      local q = make(c, "pipe", p.x - c.x, p.y - c.y)
      if e then e.destroy(); c.entities[#c.entities - 1] = q; c.entities[#c.entities] = nil end
      if q then q.set_fluid(1, { name = i % 2 == 0 and "electrolyte" or "holmium-solution", amount = 50 }) end
    end
    out[name] = { can_place = try(function() return s.can_place_entity({ name = "electromagnetic-plant", position = { c.x, c.y }, direction = 0, force = "player", build_check_type = defines.build_check_type.manual }) end) }
    if how == "ghost" then make(c, "entity-ghost", 0, 0, 0, nil, { inner_name = "electromagnetic-plant" })
    else make(c, "electromagnetic-plant", 0, 0, 0, "supercapacitor") end
  end
  meet("built", "real")
  meet("ghost", "ghost")
  -- Ghosts of pipes in a row.
  local c = cell("ghost pipes")
  for x = 0, 2 do make(c, "entity-ghost", x + 0.5, 0.5, 0, nil, { inner_name = "pipe" }) end
end

-- Every building with fluid boxes, with every fluid recipe and with none, facing each way, mirrored and not, as it is and
-- after the game's own flip left to right (H) and top to bottom (V): where its connections are, what each carries, and
-- whether a pipe to ground put at each one joins it. All on one spot, one after another.
local function flips()
  out.flips = {}
  local c = { name = "flips", x = 0, y = -300, entities = {} }
  local function state(name, recipe, direction, mirror, how)
    c.entities = {}
    local e = make(c, name, 0, 0, direction, recipe, { mirror = mirror })
    if not e then return end
    local r = { name = name, recipe = recipe, from = direction, from_mirror = mirror, asked = e.direction, asked_mirror = e.mirroring, how = how }
    if how ~= "" then r.flipped = e.flip({ horizontal = how == "h" }) end
    r.direction, r.mirror = e.direction, e.mirroring
    r.x, r.y, r.ports = e.position.x - c.x, e.position.y - c.y, {}
    plug(c, e)
    for i = 1, e.fluids_count do
      local f = e.get_fluid_box_prototype(i) and e.get_fluid_filter(i)
      for _, q in pairs(e.get_fluid_box_pipe_connections(i) or {}) do
        r.ports[#r.ports + 1] = { box = i, x = q.position.x - e.position.x, y = q.position.y - e.position.y,
          dx = q.target_position.x - q.position.x, dy = q.target_position.y - q.position.y, flow = q.flow_direction,
          type = q.connection_type, fluid = f and f.name, joined = q.target ~= nil,
          segment = e.has_fluid_segment(i) and e.get_fluid_segment_id(i) or nil }
      end
    end
    out.flips[#out.flips + 1] = r
    for _, x in ipairs(c.entities) do if x.valid then x.destroy() end end
  end
  local function all(name, recipe)
    for _, d in ipairs({ 0, 4, 8, 12 }) do for _, m in ipairs({ false, true }) do for _, how in ipairs({ "", "h", "v" }) do
      state(name, recipe, d, m, how)
    end end end
  end
  local seen = {}
  for _, k in ipairs(cells) do
    local name, recipe = k.name:match("^solo (%S+) / (%S+)$")
    name = name or k.name:match("^solo (%S+)$")
    if name then
      if not seen[name] then seen[name] = true; all(name, nil) end
      if recipe then all(name, recipe) end
    end
  end
end

script.on_event(defines.events.on_tick, function(e)
  if e.tick == 1 then
    local ok, err = pcall(function()
      s = game.create_surface("bpd-pipes", { width = 640, height = 640, default_enable_all_autoplace_controls = false })
      s.generate_with_lab_tiles = true
      s.request_to_generate_chunks({ 0, 0 }, 9)
      s.force_generate_chunk_requests()
      for _, x in pairs(s.find_entities()) do x.destroy() end
      solo()
      extra()
      flips()
    end)
    if not ok then out.errors[#out.errors + 1] = tostring(err) end
  elseif e.tick == 3 then
    for _, c in ipairs(cells) do
      local r = { name = c.name, x = c.x, y = c.y, entities = {} }
      for _, x in ipairs(c.entities) do
        r.entities[#r.entities + 1] = x.valid and try(describe, x) or "gone"
      end
      out.cells[#out.cells + 1] = r
    end
    helpers.write_file("bpd-pipe-probe/results.json", helpers.table_to_json(out), false)
  end
end)
