-- Cyanotype, dev only: which buildings a beacon reaches (docs/beacon-area.md). Run by run.ps1 on a new map in benchmark
-- mode. A beacon stands at the origin; every building with a module, crafting or drilling type is made at every half
-- tile out to 16, straight and diagonal, facing north and east, and the game's own get_beacon_effect_receivers asked.
-- Writes script-output/bpd-beacon-probe/results.json:
--   beacon: its boxes and reach; reach_by_quality; rows: {name, type, direction, x, y, box (collision), selection, reached}
--   other: named extra cases. Only documented API is used.
local TYPES = { "assembling-machine", "furnace", "rocket-silo", "mining-drill", "lab", "agricultural-tower", "beacon",
  "reactor", "boiler", "generator", "fusion-reactor", "asteroid-collector", "thruster", "inserter", "roboport" }
local out = { rows = {}, other = {}, errors = {} }

local function box(b) return { b.left_top.x, b.left_top.y, b.right_bottom.x, b.right_bottom.y } end
local function reaches(beacon, e)
  for _, r in pairs(beacon.get_beacon_effect_receivers()) do if r == e then return true end end
  return false
end

local function run()
  local s = game.create_surface("bpd-beacon", { width = 256, height = 256, default_enable_all_autoplace_controls = false })
  s.request_to_generate_chunks({ 0, 0 }, 3)
  s.force_generate_chunk_requests()
  for _, e in pairs(s.find_entities()) do e.destroy() end
  local tiles = {}
  for x = -48, 47 do for y = -48, 47 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  s.set_tiles(tiles)
  local function make(name, x, y, direction, quality)
    return s.create_entity({ name = name, position = { x, y }, direction = direction, force = "player", quality = quality })
  end
  local beacon = make("beacon", 0.5, 0.5)
  out.beacon = { x = beacon.position.x, y = beacon.position.y, box = box(beacon.bounding_box), selection = box(beacon.selection_box) }
  out.reach_by_quality = {}
  for name in pairs(prototypes.quality) do out.reach_by_quality[name] = prototypes.entity.beacon.get_supply_area_distance(name) end
  local filters = {}
  for _, t in ipairs(TYPES) do filters[#filters + 1] = { filter = "type", type = t } end
  for name, proto in pairs(prototypes.get_entity_filtered(filters)) do
    for _, direction in ipairs({ 0, 4 }) do
      local seen = {}
      for step = 0, 32 do
        for _, d in ipairs({ { 1, 0 }, { -1, 0 }, { 0, 1 }, { 0, -1 }, { 1, 1 }, { -1, -1 }, { 1, -1 } }) do
          local ok, e = pcall(make, name, 0.5 + d[1] * step / 2, 0.5 + d[2] * step / 2, direction)
          if ok and e then
            local key = e.position.x .. "," .. e.position.y
            if not seen[key] then
              seen[key] = true
              out.rows[#out.rows + 1] = { name = name, type = proto.type, direction = direction, x = e.position.x, y = e.position.y,
                box = box(e.bounding_box), selection = box(e.selection_box), reached = reaches(beacon, e) }
            end
            e.destroy()
          elseif not ok and not out.errors[name] then out.errors[name] = tostring(e) end
        end
      end
    end
  end
  -- A ghost machine, a ghost beacon, and a legendary beacon's receivers one tile further out
  local ghost = s.create_entity({ name = "entity-ghost", inner_name = "assembling-machine-2", position = { 4.5, 0.5 }, force = "player" })
  out.other.receivers_with_a_ghost_beside = #beacon.get_beacon_effect_receivers()
  ghost.destroy()
  beacon.destroy()
  local best = make("beacon", 0.5, 0.5, 0, "legendary")
  for x = 3, 9 do
    local m = make("assembling-machine-2", x + 0.5, 0.5)
    out.other["legendary beacon, machine centre " .. x .. " out"] = reaches(best, m)
    m.destroy()
  end
  best.destroy()
  -- The made-up prototypes (data.lua): the furthest machine centre each beacon reaches, by quarter tiles along the row
  local function furthest(beacon_name, machine, quality)
    local b = make(beacon_name, 0.5, 0.5, 0, quality)
    local far = -1
    for step = 8, 60 do
      local m = make(machine, 0.5 + step / 4, 0.5)
      if m then
        if reaches(b, m) then far = math.max(far, m.position.x - b.position.x) end
        m.destroy()
      end
    end
    b.destroy()
    return far
  end
  out.furthest = {}
  for _, c in ipairs({ { "beacon", "assembling-machine-2" }, { "beacon", "bpd-productivity-only" }, { "beacon", "bpd-no-slots" },
    { "beacon", "bpd-small-box" }, { "bpd-small-beacon", "assembling-machine-2" }, { "bpd-small-beacon", "bpd-small-box" },
    { "bpd-quality-beacon", "assembling-machine-2" }, { "bpd-quality-beacon", "assembling-machine-2", "uncommon" },
    { "bpd-quality-beacon", "assembling-machine-2", "legendary" } }) do
    out.furthest[table.concat(c, " > ")] = furthest(c[1], c[2], c[3])
  end
  -- An empty beacon, one with a module, and one whose module is taken out: does the list depend on its modules?
  local b, m = make("beacon", 0.5, 0.5), make("assembling-machine-2", 4.5, 0.5)
  out.modules = { empty = #b.get_beacon_effect_receivers(), empty_seen_from_machine = #(m.get_beacons() or {}) }
  b.get_module_inventory().insert({ name = "speed-module", count = 1 })
  out.modules.one = #b.get_beacon_effect_receivers()
  out.modules.one_seen_from_machine = #(m.get_beacons() or {})
end

script.on_event(defines.events.on_tick, function()
  script.on_event(defines.events.on_tick, nil)
  local ok, err = pcall(run)
  if not ok then out.errors.run = tostring(err) end
  helpers.write_file("bpd-beacon-probe/results.json", helpers.table_to_json(out), false)
end)
