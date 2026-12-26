-- Blueprint Designer, the equipment grid run (development use only): docs/vehicles.md §9 (V3).
-- Unattended. Questions:
--   SIZE    does a vehicle's grid grow with its quality (the quality's equipment_grid_*_bonus)?
--   ORDER   in what order the game writes grid pieces and their items entries (placing order or position order),
--           and whether two pieces of one equipment share one items entry (grid_count 2)
--   QUALITY how a piece of quality is written in grid and items
--   FUEL    where the grid's items entries go beside fuel
--   GHOST   equipment ghosts in a built vehicle, and a vehicle ghost's grid: written the same?
--   PASTE   a blueprint with a grid built as a ghost: its grid, and the ghost exported again
-- Writes script-output/bpd-vehicles-grid/: results.txt (NOTE, EXPORT, ERR lines), <case>.png grid shots, done.txt.
-- Only documented API (doc-html/runtime-api.json).

local OUT = "bpd-vehicles-grid/"
local lines = {}
local shots = {}
local surface

local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 0, 0 }, 5)
  surface.force_generate_chunk_requests()
  local area = { { -150, -80 }, { 150, 80 } }
  for _, e in pairs(surface.find_entities_filtered({ area = { { -300, -300 }, { 300, 300 } }, force = "enemy" })) do e.destroy() end
  for _, e in pairs(surface.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
  local tiles = {}
  for x = -150, 149 do for y = -80, 79 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
  surface.always_day = true
  surface.peaceful_mode = true
  game.forces.player.research_all_technologies()
end

local function export(case, p)
  local inv = game.create_inventory(1)
  local s = inv[1]
  s.set_stack({ name = "blueprint" })
  s.create_blueprint({ surface = surface, force = "player", area = { { p.x - 3, p.y - 3 }, { p.x + 3, p.y + 3 } }, include_fuel = true })
  local text = s.is_blueprint_setup() and s.export_stack() or nil
  log("EXPORT " .. case .. " " .. (text or "(nothing)"))
  inv.destroy()
  return text
end

local function grid_note(case, grid)
  if not grid then log("NOTE " .. case .. " no grid"); return end
  local parts = {}
  for _, q in pairs(grid.equipment) do
    parts[#parts + 1] = (q.name == "equipment-ghost" and ("ghost:" .. q.ghost_name) or q.name) .. "@" .. q.position.x .. "," .. q.position.y .. ":" .. q.quality.name
  end
  log("NOTE " .. case .. " grid " .. grid.width .. "x" .. grid.height .. " [" .. table.concat(parts, " ") .. "]")
end

local x = -140
local function at() x = x + 12; return { x, 0 } end

local function sizes()
  for _, name in ipairs({ "tank", "spidertron" }) do
    for q in pairs(prototypes.quality) do
      if q ~= "quality-unknown" then
        try("size " .. name .. " " .. q, function()
          local e = surface.create_entity({ name = name, position = { x, 40 }, quality = q, force = "player" })
          x = x + 12
          log("NOTE size " .. name .. " " .. q .. " level " .. prototypes.quality[q].level .. " grid " .. e.grid.width .. "x" .. e.grid.height)
          e.destroy()
        end)
      end
    end
  end
  x = -140
end

local function cases()
  -- ORDER and QUALITY: placed out of position order, two batteries, a rare solar panel.
  try("tank-order", function()
    local e = surface.create_entity({ name = "tank", position = at(), force = "player" })
    e.grid.put({ name = "energy-shield-equipment", position = { 0, 4 } })
    e.grid.put({ name = "battery-equipment", position = { 3, 0 } })
    e.grid.put({ name = "battery-equipment", position = { 0, 0 } })
    e.grid.put({ name = "solar-panel-equipment", position = { 1, 0 }, quality = "rare" })
    e.grid.put({ name = "solar-panel-equipment", position = { 2, 0 } })
    grid_note("tank-order", e.grid)
    shots[#shots + 1] = { name = "tank-order-grid", open = function() return e.grid end, at = e.position }
    export("tank-order", e.position)
  end)
  -- FUEL beside the grid's items
  try("tank-fuel", function()
    local e = surface.create_entity({ name = "tank", position = at(), force = "player" })
    e.grid.put({ name = "solar-panel-equipment", position = { 0, 0 } })
    e.get_inventory(defines.inventory.fuel).insert({ name = "coal", count = 10 })
    export("tank-fuel", e.position)
  end)
  -- GHOST equipment in a built vehicle
  try("tank-ghost-equipment", function()
    local e = surface.create_entity({ name = "tank", position = at(), force = "player" })
    e.grid.put({ name = "battery-equipment", position = { 0, 0 } })
    e.grid.put({ name = "energy-shield-equipment", position = { 2, 0 }, ghost = true })
    grid_note("tank-ghost-equipment", e.grid)
    shots[#shots + 1] = { name = "tank-ghost-equipment-grid", open = function() return e.grid end, at = e.position }
    export("tank-ghost-equipment", e.position)
  end)
  -- A vehicle ghost's grid
  try("tank-entity-ghost", function()
    local e = surface.create_entity({ name = "entity-ghost", inner_name = "tank", position = at(), force = "player" })
    grid_note("tank-entity-ghost", e.grid)
    if e.grid then
      try("ghost put", function() e.grid.put({ name = "energy-shield-equipment", position = { 0, 0 }, ghost = true }) end)
      try("ghost put real", function() e.grid.put({ name = "battery-equipment", position = { 3, 0 } }) end)
      grid_note("tank-entity-ghost after put", e.grid)
      shots[#shots + 1] = { name = "tank-entity-ghost-grid", open = function() return e.grid end, at = e.position }
    end
    export("tank-entity-ghost", e.position)
  end)
  -- SIZE in use: a legendary spidertron with a piece past the normal grid
  try("spidertron-legendary", function()
    local e = surface.create_entity({ name = "spidertron", position = at(), quality = "legendary", force = "player" })
    local ok = e.grid.put({ name = "exoskeleton-equipment", position = { e.grid.width - 2, e.grid.height - 4 } })
    log("NOTE spidertron-legendary put past the normal grid: " .. tostring(ok ~= nil))
    grid_note("spidertron-legendary", e.grid)
    shots[#shots + 1] = { name = "spidertron-legendary-grid", open = function() return e.grid end, at = e.position }
    export("spidertron-legendary", e.position)
  end)
end

-- PASTE: tank-order's export built as a ghost; its grid, and the ghost exported again.
local function paste(player)
  try("paste", function()
    local text
    for _, l in ipairs(lines) do if string.sub(l, 1, 18) == "EXPORT tank-order " then text = string.sub(l, 19) end end
    if not text then log("ERR paste no tank-order export"); return end
    local p = { 0, 30 }
    player.teleport({ -4, 26 }, surface)
    local inv = game.create_inventory(1)
    inv[1].import_stack(text)
    local ghosts = inv[1].build_blueprint({ surface = surface, force = "player", position = p, build_mode = defines.build_mode.forced })
    inv.destroy()
    for _, g in pairs(ghosts or {}) do
      log("NOTE paste ghost " .. g.name .. " " .. (g.ghost_name or "") .. " item_requests " .. helpers.table_to_json(g.insert_plan or {}))
      grid_note("paste ghost", g.grid)
      shots[#shots + 1] = { name = "paste-ghost-grid", open = function() return g.grid end, at = g.position }
      export("paste-ghost", g.position)
    end
  end)
end

local shot_index, shot_phase = 1, 0
local function screenshots(player)
  local b = shots[shot_index]
  if not b then return true end
  if shot_phase == 0 then
    player.teleport({ b.at.x, b.at.y + 6 })
    try("open " .. b.name, function() player.opened = b.open() end)
    shot_phase = 1
  elseif shot_phase == 3 then
    if player.opened then
      game.take_screenshot({ player = player, show_gui = true, path = OUT .. b.name .. ".png", anti_alias = true })
    else
      log("NOTE " .. b.name .. ": its window didn't open")
    end
  elseif shot_phase == 5 then
    player.opened = nil
    shot_index, shot_phase = shot_index + 1, -1
  end
  shot_phase = shot_phase + 1
  return false
end

script.on_event(defines.events.on_tick, function(event)
  local player = game.players[1]
  if event.tick == 30 then
    try("prepare", prepare)
  elseif event.tick == 60 then
    try("sizes", sizes)
    try("cases", cases)
    if player then try("god", function() player.set_controller({ type = defines.controllers.god }) end) end
  elseif event.tick == 90 then
    if player then paste(player) end
  elseif event.tick > 120 then
    if not player or screenshots(player) then
      helpers.write_file(OUT .. "done.txt", "done\n", false)
      script.on_event(defines.events.on_tick, nil)
    end
  end
end)
