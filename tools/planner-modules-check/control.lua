-- Blueprint Designer, the upgrade planner module check (development use only): docs/upgrade-modules.md §8 step 4.
-- Unattended. data.lua (written by run.ps1, made by UpgradeModulesGameCheck) holds the designer's blueprint, its
-- planner and the regions (boxes relative to the iron chest's centre). The script builds the blueprint, carries out
-- the module requests, exports it, runs upgrade_area with the planner over each region in turn, applies every
-- upgrade, carries out each item request proxy's removal and insert plans, and exports again.
-- Writes script-output/bpd-planner-check/results.txt:
--   BUILT original <string>      what it built from the designer's blueprint, modules in
--   PLANNER <string>             the designer's planner as the game exports it back
--   MARKED <region> <name> <x,y> <target>   what upgrade_area marked
--   PLAN <region> <name> <json>  an item request proxy's plans before they are carried out
--   BUILT upgraded <string>      the blueprint after the planner
--   ERR <what> <message>
-- Only documented API (doc-html/runtime-api.json).

local data = require("data")
local OUT = "bpd-planner-check/"
local lines = {}
local surface, player

local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end
local function fmt(n) return string.format("%.9g", n) end

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 0, 0 }, 4)
  surface.force_generate_chunk_requests()
  local area = { { -120, -120 }, { 120, 120 } }
  for _, e in pairs(surface.find_entities_filtered({ area = { { -300, -300 }, { 300, 300 } }, force = "enemy" })) do e.destroy() end
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = area })
  local tiles = {}
  for x = -120, 119 do for y = -120, 119 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
  surface.always_day = true
  surface.peaceful_mode = true
  game.forces.player.research_all_technologies()
end

local AREA = { { -60, -40 }, { 80, 60 } }

local function export_area(case)
  local inv = game.create_inventory(1)
  local s = inv[1]
  s.set_stack({ name = "blueprint" })
  s.create_blueprint({ surface = surface, force = "player", area = AREA })
  log("BUILT " .. case .. " " .. (s.is_blueprint_setup() and s.export_stack() or "(nothing)"))
  inv.destroy()
end

-- Carries out every item request proxy: its removal plan, then its insert plan, slot by slot; then removes it.
local function fulfil(region)
  for _, p in pairs(surface.find_entities_filtered({ area = AREA, type = "item-request-proxy" })) do
    local t = p.proxy_target
    if region then
      log("PLAN " .. region .. " " .. (t and t.name or "?") .. " " .. helpers.table_to_json({ insert_plan = p.insert_plan, removal_plan = p.removal_plan }))
    end
    if t and t.valid then
      for _, r in pairs(p.removal_plan or {}) do
        for _, at in pairs(r.items.in_inventory or {}) do
          local inv = t.get_inventory(at.inventory)
          if inv then inv[at.stack + 1].clear() else log("ERR removal no inventory " .. at.inventory .. " on " .. t.name) end
        end
      end
      for _, r in pairs(p.insert_plan or {}) do
        for _, at in pairs(r.items.in_inventory or {}) do
          local inv = t.get_inventory(at.inventory)
          if not inv then log("ERR insert no inventory " .. at.inventory .. " on " .. t.name)
          elseif not inv[at.stack + 1].set_stack({ name = r.id.name, quality = r.id.quality or "normal", count = at.count or 1 }) then
            log("ERR insert refused " .. r.id.name .. " in " .. t.name .. " slot " .. at.stack)
          end
        end
      end
    end
    p.destroy()
  end
end

local function run()
  player.teleport({ -4, -4 }, surface)
  player.cursor_stack.import_stack(data.original)
  player.build_from_cursor({ position = { 0, 0 } })
  player.clear_cursor()
  for _, g in pairs(surface.find_entities_filtered({ area = AREA, type = "entity-ghost" })) do g.revive() end
  fulfil(nil)
  export_area("original")

  local chest = surface.find_entities_filtered({ area = AREA, name = "iron-chest" })[1]
  local cx, cy = chest.position.x, chest.position.y
  local inv = game.create_inventory(1)
  local planner = inv[1]
  planner.import_stack(data.planner)
  log("PLANNER " .. planner.export_stack())
  local logged = {}
  for _, r in ipairs(data.regions) do
    local area = { { cx + r.area[1][1], cy + r.area[1][2] }, { cx + r.area[2][1], cy + r.area[2][2] } }
    -- A region with its own planner (the probe's B cases) uses it.
    local item = planner
    if r.planner then
      local own = game.create_inventory(1)
      own[1].import_stack(r.planner)
      item = own[1]
    end
    try("upgrade_area " .. r.name, function() surface.upgrade_area({ area = area, force = "player", player = player, item = item }) end)
    for _, e in pairs(surface.find_entities_filtered({ area = AREA })) do
      if e.valid and e.to_be_upgraded() and not logged[e.unit_number] then
        logged[e.unit_number] = true
        local target, quality = e.get_upgrade_target()
        log("MARKED " .. r.name .. " " .. e.name .. " " .. fmt(e.position.x - cx) .. "," .. fmt(e.position.y - cy) .. " " .. (target and target.name or "?") .. " " .. (quality and quality.name or "?"))
      end
    end
  end
  -- Apply every upgrade (an underground's other end comes back with it), then carry out the module plans.
  local marked = {}
  for _, e in pairs(surface.find_entities_filtered({ area = AREA })) do if e.valid and e.to_be_upgraded() then marked[#marked + 1] = e end end
  for _, e in ipairs(marked) do
    if e.valid and e.to_be_upgraded() then try("apply_upgrade " .. e.name, function() e.apply_upgrade() end) end
  end
  fulfil("upgraded")
  inv.destroy()
  export_area("upgraded")
end

script.on_event(defines.events.on_tick, function(e)
  if e.tick == 30 then
    player = game.players[1]
    try("prepare", prepare)
  elseif e.tick == 60 then
    try("run", run)
  elseif e.tick == 90 then
    helpers.write_file(OUT .. "done.txt", "done", false)
    script.on_event(defines.events.on_tick, nil)
  end
end)
