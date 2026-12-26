-- Blueprint Designer, the upgrade planner's module settings probe (development use only): docs/upgrade-modules.md.
-- Unattended. For each case it places machines (or underground belts) with modules, makes an upgrade planner with
-- set_mapper, runs LuaSurface.upgrade_area over the case's box, and writes script-output/planner-modules-probe/results.txt:
--   CASE <id>
--   PLANNER <id> <export string>           the planner as the game writes it (module_filter, module_limit, module_slots)
--   MARKED <id> <n> <json>                 entity n after the box: name, quality, modules, to_be_upgraded, target
--   PROXY <id> <n> <json>                  the item request proxy on entity n: insert_plan, removal_plan
--   APPLIED <id> <n> <json>                entity n after apply_upgrade, and its proxy's plans then
--   GHOST <id> <json>                    every entity ghost in the case's box after the planner
--   ERR <what> <message>
-- Only documented API (doc-html/runtime-api.json).

local OUT = "planner-modules-probe/"
local lines = {}
local surface, player

local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end
local json = helpers.table_to_json

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 0, 0 }, 8)
  surface.force_generate_chunk_requests()
  local area = { { -250, -60 }, { 250, 60 } }
  for _, e in pairs(surface.find_entities_filtered({ area = { { -400, -400 }, { 400, 400 } }, force = "enemy" })) do e.destroy() end
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  local tiles = {}
  for x = -250, 249 do for y = -60, 59 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
  surface.always_day = true
  surface.peaceful_mode = true
  game.forces.player.research_all_technologies()
end

local S1, S2, E1, P1 = "speed-module", "speed-module-2", "efficiency-module", "productivity-module"
local A1, A2, A3 = "assembling-machine-1", "assembling-machine-2", "assembling-machine-3"

-- Each case: mappers { {from=..., to=...}, ... } and things { {name, modules, recipe?, quality?} | {underground=true} }.
local cases = {
  { id = "A-module", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = S2 } } },
    things = { { A2, { S1, S1 } }, { A3, { S1, S1, S1, S1 } } } },
  { id = "B-limit2", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = S2, module_limit = 2 } } },
    things = { { A3, { S1, S1, S1, S1 } }, { A3, { S1, E1, S1, E1 } } } },
  { id = "C-limit-counts-existing", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = S2, module_limit = 2 } } },
    things = { { A3, { S2, S1, S1, S1 } } } },
  { id = "D-filter", mappers = { { from = { type = "item", name = S1, module_filter = { name = A3 } }, to = { type = "item", name = S2 } } },
    things = { { A2, { S1, S1 } }, { A3, { S1, S1, S1, S1 } } } },
  { id = "E-filter-quality", mappers = { { from = { type = "item", name = S1, module_filter = { name = A3, quality = "rare", comparator = ">=" } }, to = { type = "item", name = S2 } } },
    things = { { A3, { S1, S1, S1, S1 } }, { A3, { S1, S1, S1, S1 }, nil, "rare" }, { A3, { S1, S1, S1, S1 }, nil, "legendary" } } },
  { id = "F-slots", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A3,
      module_slots = { { name = S2 }, {}, { name = P1 }, { name = E1, quality = "rare" } } } } },
    things = { { A2, { S1, S1 } } } },
  { id = "G-slots-quality-only", mappers = { { from = { type = "entity", name = A3 }, to = { type = "entity", name = A3, quality = "rare",
      module_slots = { { name = S2 }, { name = S2 }, {}, {} } } } },
    things = { { A3, { S1, S1, S1, S1 } } } },
  { id = "H-slots-same-building", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A2,
      module_slots = { { name = S2 }, { name = S2 } } } } },
    things = { { A2, { S1, S1 } }, { A2, {} } } },
  { id = "I-slots-disallowed", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A3,
      module_slots = { { name = P1 }, { name = P1 }, { name = S1 }, {} } } } },
    things = { { A2, { S1, S1 }, "wooden-chest" } } },
  { id = "J-slots-too-many", mappers = { { from = { type = "entity", name = A1 }, to = { type = "entity", name = A2,
      module_slots = { { name = S1 }, { name = S1 }, { name = S1 }, { name = S1 } } } } },
    things = { { A1, {} } } },
  { id = "K-both", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A3 } },
      { from = { type = "item", name = S1 }, to = { type = "item", name = S2 } } },
    things = { { A2, { S1, S1 } } } },
  { id = "L-both-slots", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A3, module_slots = { { name = E1 }, { name = E1 }, {}, {} } } },
      { from = { type = "item", name = S1 }, to = { type = "item", name = S2 } } },
    things = { { A2, { S1, S1 } } } },
  { id = "M-limit-quality", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = S2, quality = "rare", module_limit = 3 } } },
    things = { { A3, { S1, S1, S1, S1 } } } },
  { id = "N-limit-zero", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = S2, module_limit = 0 } } },
    things = { { A3, { S1, S1, S1, S1 } } } },
  { id = "O-underground", mappers = { { from = { type = "entity", name = "underground-belt" }, to = { type = "entity", name = "fast-underground-belt" } } },
    things = { { underground = true } } },
  { id = "Q-from-quality", mappers = { { from = { type = "item", name = S1, quality = "uncommon", comparator = "=" }, to = { type = "item", name = S2 } } },
    things = { { A3, { S1, S1 .. "@uncommon", S1 .. "@rare", S1 .. "@uncommon" } } } },
  { id = "R-from-ge-rare", mappers = { { from = { type = "item", name = S1, quality = "rare", comparator = ">=" }, to = { type = "item", name = S2 } } },
    things = { { A3, { S1, S1 .. "@rare", S1 .. "@epic", S1 .. "@legendary" } } } },
  { id = "S-to-keeps-quality", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = S2 } } },
    things = { { A3, { S1 .. "@rare", S1, S1 .. "@legendary", "" } } } },
  { id = "T-limit-other-quality", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = S2, module_limit = 2 } } },
    things = { { A3, { S2 .. "@rare", S1, S1, S1 } }, { A3, { S1 .. "@rare", S1, S1 .. "@rare", S1 } } } },
  { id = "U-two-mappers", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = "speed-module-3", module_limit = 2 } },
      { from = { type = "item", name = S2 }, to = { type = "item", name = "speed-module-3", module_limit = 2 } } },
    things = { { A3, { S1, S2, S1, S2 } } } },
  { id = "V-refused-to", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = P1 } } },
    things = { { A3, { S1, S1, S1, S1 }, "wooden-chest" }, { beacon = true, modules = { S1, S1 } }, { A3, { S1, S1, S1, S1 } } } },
  { id = "W-filter-normal", mappers = { { from = { type = "item", name = S1, module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = S2 } } },
    things = { { A3, { S1, S1, S1, S1 } }, { A3, { S1, S1, S1, S1 }, nil, "rare" } } },
  { id = "X-filter-beacon", mappers = { { from = { type = "item", name = S1, module_filter = { name = "beacon" } }, to = { type = "item", name = S2 } } },
    things = { { beacon = true, modules = { S1, S1 } }, { A3, { S1, S1, S1, S1 } } } },
  { id = "Y-ghost-module", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = S2, module_limit = 1 } } },
    things = { { ghost = true, name = A3, modules = { S1, S1, S1, S1 } } } },
  { id = "Z-ghost-slots", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A3, module_slots = { { name = E1 }, {}, { name = S2 } } } } },
    things = { { ghost = true, name = A2, modules = { S1, S1 } } } },
  { id = "AA-building-to-no-quality", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A3 } } },
    things = { { A2, { S1, S1 }, nil, "rare" }, { ghost = true, name = A2, modules = { S1 }, quality = "rare" } } },
  { id = "AB-building-no-to", mappers = { { from = { type = "entity", name = A2 } } },
    things = { { A2, { S1, S1 }, nil, "rare" } } },
  { id = "AC-filter-after-building", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A3 } },
      { from = { type = "item", name = S1, module_filter = { name = A3 } }, to = { type = "item", name = S2 } } },
    things = { { A2, { S1, S1 } } } },
  { id = "AD-order-quality", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = S2, quality = "rare", module_limit = 1 } } },
    things = { { A3, { S1 .. "@epic", S1, "", "" } } } },
  { id = "AE-two-mappers-limit4", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = "speed-module-3", module_limit = 2 } },
      { from = { type = "item", name = S2 }, to = { type = "item", name = "speed-module-3", module_limit = 4 } } },
    things = { { A3, { S1, S2, S1, S2 } } } },
  { id = "AF-chain", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = S2 } },
      { from = { type = "item", name = S2 }, to = { type = "item", name = "speed-module-3" } } },
    things = { { A3, { S1, S2, S1, S2 } } } },
  { id = "AG-underground-mixed", mappers = { { from = { type = "entity", name = "underground-belt", quality = "normal", comparator = "=" }, to = { type = "entity", name = "fast-underground-belt" } } },
    things = { { underground = true, qualities = { "normal", "rare" } } } },
  { id = "AH-fewer-slots", mappers = { { from = { type = "entity", name = A3 }, to = { type = "entity", name = A2 } } },
    things = { { A3, { S1, S2, E1, S1 } } } },
  { id = "AI-long-pair", mappers = { { from = { type = "entity", name = "fast-underground-belt" }, to = { type = "entity", name = "underground-belt" } } },
    things = { { underground = true, name = "fast-underground-belt", dist = 7 } } },
  { id = "AJ-uninstall", mappers = { { from = { type = "item", name = S1 }, to = { type = "item", name = "empty-module-slot" } } },
    things = { { A3, { S1, S2, S1, "" } }, { ghost = true, name = A3, modules = { S1, S2 } } } },
  { id = "AK-install", mappers = { { from = { type = "item", name = "empty-module-slot" }, to = { type = "item", name = S2, module_limit = 2 } } },
    things = { { A3, { S1, "", "", "" } }, { A3, { S2, "", "", "" } }, { ghost = true, name = A3, modules = {} } } },
  { id = "AL-install-refused", mappers = { { from = { type = "item", name = "empty-module-slot" }, to = { type = "item", name = P1 } } },
    things = { { A3, { "", "", "", "" }, "wooden-chest" }, { beacon = true, modules = { "", "" } } } },
  -- The planner check's region 10 (upgrade-modules.md §8.4): which rule left an upgraded machine's modules alone.
  { id = "AM-any-filter-after", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A3 } },
      { from = { type = "item", name = E1, module_filter = { name = A3 } }, to = { type = "item", name = "efficiency-module-3" } } },
    things = { { A2, { E1, E1 } } } },
  { id = "AN-normal-filter-after", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A3 } },
      { from = { type = "item", name = E1, module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = "efficiency-module-3" } } },
    things = { { A2, { E1, E1 } } } },
  { id = "AO-first-from-plain", mappers = { { from = { type = "item", name = E1, module_filter = { name = "beacon" } }, to = { type = "item", name = "efficiency-module-2" } },
      { from = { type = "item", name = E1, module_filter = { name = A3 } }, to = { type = "item", name = "efficiency-module-3" } } },
    things = { { A3, { E1, E1, "", "" } } } },
  { id = "AP-fail-and-fill", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A3 } },
      { from = { type = "item", name = E1, module_filter = { name = A3 } }, to = { type = "item", name = "efficiency-module-3" } },
      { from = { type = "item", name = "empty-module-slot", module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = P1, module_limit = 1 } } },
    things = { { A2, { E1, E1 } } } },
  { id = "AQ-control-plain", mappers = { { from = { type = "item", name = E1, module_filter = { name = A3 } }, to = { type = "item", name = "efficiency-module-3" } },
      { from = { type = "item", name = "empty-module-slot", module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = P1, module_limit = 1 } } },
    things = { { A3, { E1, E1, "", "" } } } },
  { id = "AR-first-from-upgraded", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A3 } },
      { from = { type = "item", name = E1, module_filter = { name = "beacon" } }, to = { type = "item", name = "efficiency-module-2" } },
      { from = { type = "item", name = E1, module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = "efficiency-module-3" } } },
    things = { { A2, { E1, E1 } } } },
  { id = "AS-recipe-refuses-fill", mappers = { { from = { type = "item", name = "empty-module-slot" }, to = { type = "item", name = P1, module_limit = 1 } },
      { from = { type = "item", name = E1 }, to = { type = "item", name = "efficiency-module-2" } } },
    things = { { A3, { E1, "", "", "" }, "wooden-chest" } } },
  -- One factor at a time from the planner check's region 2, which changed modules in an upgraded machine.
  { id = "BA-r2", mappers = { { from = { type = "entity", name = A2, quality = "normal", comparator = "=" }, to = { type = "entity", name = A3 } }, { from = { type = "item", name = S1, module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = "speed-module-3", quality = "uncommon", module_limit = 2 } }, { from = { type = "item", name = "empty-module-slot", module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = P1, module_limit = 1 } } }, things = { { A2, { S1, S1 } } } },
  { id = "BB-from-any", mappers = { { from = { type = "entity", name = A2 }, to = { type = "entity", name = A3 } }, { from = { type = "item", name = S1, module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = "speed-module-3", quality = "uncommon", module_limit = 2 } }, { from = { type = "item", name = "empty-module-slot", module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = P1, module_limit = 1 } } }, things = { { A2, { S1, S1 } } } },
  { id = "BC-filter-any", mappers = { { from = { type = "entity", name = A2, quality = "normal", comparator = "=" }, to = { type = "entity", name = A3 } }, { from = { type = "item", name = S1, module_filter = { name = A3 } }, to = { type = "item", name = "speed-module-3", quality = "uncommon", module_limit = 2 } }, { from = { type = "item", name = "empty-module-slot", module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = P1, module_limit = 1 } } }, things = { { A2, { S1, S1 } } } },
  { id = "BD-efficiency", mappers = { { from = { type = "entity", name = A2, quality = "normal", comparator = "=" }, to = { type = "entity", name = A3 } }, { from = { type = "item", name = E1, module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = "efficiency-module-3", quality = "uncommon", module_limit = 2 } }, { from = { type = "item", name = "empty-module-slot", module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = P1, module_limit = 1 } } }, things = { { A2, { E1, E1 } } } },
  { id = "BE-r2-plus-any", mappers = { { from = { type = "entity", name = A2, quality = "normal", comparator = "=" }, to = { type = "entity", name = A3 } }, { from = { type = "item", name = S1, module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = "speed-module-3", quality = "uncommon", module_limit = 2 } }, { from = { type = "item", name = "empty-module-slot", module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = P1, module_limit = 1 } }, { from = { type = "item", name = E1, module_filter = { name = A3 } }, to = { type = "item", name = "efficiency-module-3" } } }, things = { { A2, { S1, E1 } } } },
  { id = "BF-r10", mappers = { { from = { type = "entity", name = A2, quality = "normal", comparator = "=" }, to = { type = "entity", name = A3 } }, { from = { type = "item", name = "empty-module-slot", module_filter = { name = A3, quality = "normal", comparator = "=" } }, to = { type = "item", name = P1, module_limit = 1 } }, { from = { type = "item", name = E1, module_filter = { name = "beacon" } }, to = { type = "item", name = "efficiency-module-2", quality = "rare", module_limit = 1 } }, { from = { type = "item", name = E1, module_filter = { name = A3 } }, to = { type = "item", name = "efficiency-module-3" } } }, things = { { A2, { E1, E1 } } } },
  { id = "P-underground-output", box_output = true, mappers = { { from = { type = "entity", name = "underground-belt" }, to = { type = "entity", name = "fast-underground-belt" } } },
    things = { { underground = true } } },
}
-- run.ps1 -Only O,P sets this through only.lua (a Lua chunk returning a list of case-id prefixes), else every case runs.
local ok_only, only = pcall(require, "only")
if ok_only and only then
  local kept = {}
  for _, c in ipairs(cases) do for _, p in ipairs(only) do if c.id:sub(1, #p) == p then kept[#kept + 1] = c end end end
  cases = kept
end

local function split(m)
  if m == "" then return nil end
  local name, q = m:match("^([^@]+)@(.+)$")
  if name then return name, q end
  return m, "normal"
end

local function module_list(e)
  local ok, inv = pcall(function() return e.get_module_inventory() end)
  local out = {}
  if ok and inv then for i = 1, #inv do local s = inv[i]; out[i] = s.valid_for_read and (s.name .. "@" .. s.quality.name) or "" end end
  return out
end

local function state(e)
  if not e.valid then return { valid = false } end
  if e.type == "entity-ghost" then return { ghost_name = e.ghost_name, quality = e.quality.name, insert_plan = e.insert_plan } end
  local t, q = e.get_upgrade_target()
  return { name = e.name, quality = e.quality.name, position = e.position, modules = module_list(e),
    to_be_upgraded = e.to_be_upgraded(), target = t and t.name, target_quality = q and q.name }
end

local function proxy_of(e, area)
  for _, p in pairs(surface.find_entities_filtered({ area = area, type = "item-request-proxy" })) do
    if p.proxy_target == e then return p end
  end
end

local function run_case(c, x, y0)
  log("CASE " .. c.id)
  local placed = {}
  local area = { { x - 4, y0 - 4 }, { x + 30, y0 + 4 } }
  for i, t in ipairs(c.things) do
    local px = x + (i - 1) * 5 + 1.5
    if t.underground then
      local un, d, qs = t.name or "underground-belt", t.dist or 4, t.qualities or { "normal", "normal" }
      local a = surface.create_entity({ name = un, position = { px, y0 + 0.5 }, direction = defines.direction.east, type = "input", force = "player", quality = qs[1] })
      local b = surface.create_entity({ name = un, position = { px + d, y0 + 0.5 }, direction = defines.direction.east, type = "output", force = "player", quality = qs[2] })
      placed[#placed + 1] = a
      placed[#placed + 1] = b
      local ex = c.box_output and px + d or px -- the box takes one end only
      area = { { ex - 0.9, y0 + 0.1 }, { ex + 0.9, y0 + 0.9 } }
      log("NOTE " .. c.id .. " paired " .. tostring(a.underground_belt_neighbour == b))
    elseif t.ghost then
      local g = surface.create_entity({ name = "entity-ghost", inner_name = t.name, position = { px, y0 + 1.5 }, force = "player", quality = t.quality or "normal" })
      g.set_recipe("iron-gear-wheel")
      local plan = {}
      for k, m in ipairs(t.modules) do
        local name, q = split(m)
        plan[#plan + 1] = { id = { name = name, quality = q }, items = { in_inventory = { { inventory = defines.inventory.crafter_modules, stack = k - 1 } } } }
      end
      g.insert_plan = plan
      placed[#placed + 1] = g
    else
      local e = surface.create_entity({ name = t.beacon and "beacon" or t[1], position = { px, y0 + 1.5 }, force = "player", quality = t[4] or "normal" })
      if not t.beacon then e.set_recipe(t[3] or "iron-gear-wheel") end
      local inv = e.get_module_inventory()
      for k, m in ipairs(t.beacon and t.modules or t[2]) do
        local name, q = split(m)
        if name then inv[k].set_stack({ name = name, count = 1, quality = q }) end
      end
      placed[#placed + 1] = e
    end
  end
  local inv = game.create_inventory(1)
  local st = inv[1]
  st.set_stack({ name = "upgrade-planner" })
  for i, m in ipairs(c.mappers) do
    try(c.id .. " from " .. i, function() st.set_mapper(i, "from", m.from) end)
    if m.to then try(c.id .. " to " .. i, function() st.set_mapper(i, "to", m.to) end) end
  end
  log("PLANNER " .. c.id .. " " .. st.export_stack())
  try(c.id .. " upgrade_area", function() surface.upgrade_area({ area = area, force = "player", item = st, player = player }) end)
  local wide = { { x - 4, y0 - 4 }, { x + 30, y0 + 4 } }
  for _, g in pairs(surface.find_entities_filtered({ area = wide, type = "entity-ghost" })) do
    log("GHOST " .. c.id .. " " .. json({ ghost_name = g.ghost_name, quality = g.quality.name, insert_plan = g.insert_plan,
      to_be_upgraded = g.to_be_upgraded() }))
  end
  for n, e in ipairs(placed) do
    log("MARKED " .. c.id .. " " .. n .. " " .. json(state(e)))
    local p = proxy_of(e, wide)
    if p then log("PROXY " .. c.id .. " " .. n .. " " .. json({ insert_plan = p.insert_plan, removal_plan = p.removal_plan })) end
  end
  for n, e in ipairs(placed) do
    if e.valid and e.to_be_upgraded() then
      local ok, new, other = pcall(function() return e.apply_upgrade() end)
      if not ok then log("ERR " .. c.id .. " apply " .. n .. " " .. tostring(new))
      else
        if new then placed[n] = new end
        if other then log("NOTE " .. c.id .. " apply " .. n .. " also upgraded the other end: " .. other.name) end
      end
    end
  end
  for n, e in ipairs(placed) do
    if e.valid then
      local p = proxy_of(e, wide)
      log("APPLIED " .. c.id .. " " .. n .. " " .. json({ state = state(e), insert_plan = p and p.insert_plan, removal_plan = p and p.removal_plan }))
    else
      log("APPLIED " .. c.id .. " " .. n .. " " .. json({ valid = false }))
    end
  end
  inv.destroy()
end

script.on_event(defines.events.on_tick, function(e)
  if e.tick == 30 then
    player = game.players[1]
    try("prepare", prepare)
  elseif e.tick == 60 then
    for i, c in ipairs(cases) do try(c.id, run_case, c, -240 + ((i - 1) % 15) * 32, math.floor((i - 1) / 15) * 20 - 20) end
  elseif e.tick == 90 then
    helpers.write_file(OUT .. "done.txt", "done", false)
    script.on_event(defines.events.on_tick, nil)
  end
end)
