-- Blueprint Designer, the blueprint setup check (development use only): docs/blueprint-setup.md §6 step 1, §9.
-- Run as a scenario through run.ps1, which writes bp.lua: { hands = bool, basic = <Basic Block's string> }.
--   Unattended (hands = false): by script, then done.txt.
--     ICONS   default icons of new groups that tell the spec's three rules apart (§3.3).
--     ICONTYPE which signal types a blueprint's icons take, read back and exported (§3.2).
--     LABEL   label lengths and the empty label, read back (§3.1).
--     ITEM    a blueprint, book and planners with every field set, as the game exports them (key order, §1).
--     PLACE   where build_blueprint puts gridded blueprints: absolute, relative, turned, Basic Block (§4.3).
--   Hands (hands = true): items in the inventory and a panel of steps; Done writes NOTE and ITEM lines.
-- Writes script-output/bpd-blueprint-setup-check/results.txt. Only documented API (doc-html/runtime-api.json).

local BP = require("bp")
local OUT = "bpd-blueprint-setup-check/"
local lines = {}
local surface, scratch

local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end
local function json(t) return helpers.table_to_json(t) end
local function try(label, fn, ...)
  local ok, err = pcall(fn, ...)
  if not ok then log("ERR " .. label .. " " .. tostring(err)) end
  return ok, err
end

local AREA = { { -96, -96 }, { 320, 224 } }

local function prepare()
  surface = game.surfaces.nauvis
  surface.request_to_generate_chunks({ 112, 64 }, 9)
  surface.force_generate_chunk_requests()
  for _, e in pairs(surface.find_entities(AREA)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = AREA })
  local tiles = {}
  for x = AREA[1][1], AREA[2][1] - 1 do
    for y = AREA[1][2], AREA[2][2] - 1 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end
  end
  surface.set_tiles(tiles)
  surface.always_day = true
end

local function create(spec)
  spec.force = spec.force or "player"
  local e = surface.create_entity(spec)
  if not e then error("could not create " .. spec.name .. " at " .. spec.position[1] .. "," .. spec.position[2]) end
  return e
end

local function row(name, count, x, y, step)
  for i = 0, count - 1 do create({ name = name, position = { x + i * (step or 2), y } }) end
end

local function stack_blueprint()
  local s = scratch[1]
  s.set_stack({ name = "blueprint" })
  return s
end

-- ---- Default icons (§3.3): each group in its own 24-wide strip along y = 40 ----

local GROUPS = {
  { "G1 1 belt + 1 inserter", function(x, y)
      create({ name = "transport-belt", position = { x, y } }); create({ name = "inserter", position = { x + 3, y } })
    end },
  { "G2 4 straight rails + 1 locomotive", function(x, y)
      for i = 0, 3 do create({ name = "straight-rail", position = { x + 1 + 2 * i, y + 1 }, direction = 4 }) end
      create({ name = "locomotive", position = { x + 4, y + 1 }, orientation = 0.25 })
    end },
  { "G3 1 assembler + 4 belts (0.44)", function(x, y)
      create({ name = "assembling-machine-1", position = { x + 1.5, y + 1.5 } }); row("transport-belt", 4, x + 5, y, 1)
    end },
  { "G4 1 assembler + 5 belts (0.56)", function(x, y)
      create({ name = "assembling-machine-1", position = { x + 1.5, y + 1.5 } }); row("transport-belt", 5, x + 5, y, 1)
    end },
  { "G5 2 assemblers + 9 belts (0.50)", function(x, y)
      create({ name = "assembling-machine-1", position = { x + 1.5, y + 1.5 } }); create({ name = "assembling-machine-1", position = { x + 5.5, y + 1.5 } })
      row("transport-belt", 9, x, y + 5, 1)
    end },
  { "G6 curved rails: 2 curved-rail-a + 2 straight", function(x, y)
      for _, spec in ipairs({ { "curved-rail-a", x + 4, y + 4, 0 }, { "curved-rail-a", x + 12, y + 4, 0 },
        { "straight-rail", x + 1, y + 11, 0 }, { "straight-rail", x + 17, y + 11, 0 } }) do
        local ok, err = pcall(create, { name = spec[1], position = { spec[2], spec[3] }, direction = spec[4] })
        if not ok then log("ERR G6 " .. tostring(err)) end
      end
    end },
  { "G7 1 inserter on 200 concrete", function(x, y)
      local t = {}
      for i = 0, 19 do for j = 0, 9 do t[#t + 1] = { name = "concrete", position = { x + i, y + j } } end end
      surface.set_tiles(t)
      create({ name = "inserter", position = { x + 2.5, y + 2.5 } })
    end },
  { "G8 1 big pole + 3 inserters (0.75) ", function(x, y)
      create({ name = "big-electric-pole", position = { x + 1, y + 1 } }); row("inserter", 3, x + 4.5, y + 0.5, 2)
    end },
  { "G9 1 big pole + 2 belts (0.50)", function(x, y)
      create({ name = "big-electric-pole", position = { x + 1, y + 1 } }); row("transport-belt", 2, x + 4.5, y + 0.5, 1)
    end },
  { "G10 3 belts + 2 undergrounds", function(x, y)
      row("transport-belt", 3, x + 0.5, y + 0.5, 1)
      create({ name = "underground-belt", position = { x + 6.5, y + 0.5 }, direction = 4, type = "input" })
      create({ name = "underground-belt", position = { x + 9.5, y + 0.5 }, direction = 4, type = "output" })
    end },
}

local function counts(area)
  local holds = {}
  for _, e in pairs(surface.find_entities_filtered({ area = area, force = "player" })) do holds[e.name] = (holds[e.name] or 0) + 1 end
  for _, t in pairs(surface.find_tiles_filtered({ area = area })) do
    if t.name ~= "lab-dark-1" and t.name ~= "lab-dark-2" then holds["tile:" .. t.name] = (holds["tile:" .. t.name] or 0) + 1 end
  end
  return holds
end

local function default_icons()
  for i, g in ipairs(GROUPS) do
    local x, y = -88 + (i - 1) * 24, 40
    try("group " .. g[1], function()
      g[2](x, y)
      local area = { { x - 2, y - 2 }, { x + 21, y + 16 } }
      local s = stack_blueprint()
      s.create_blueprint({ surface = surface, force = "player", area = area, include_trains = true, include_modules = true, always_include_tiles = true })
      log("ICONS " .. g[1] .. " " .. json({ holds = counts(area), default = s.default_icons or {} }))
    end)
  end
end

-- ---- Icon types (§3.2) and labels (§3.1) ----

local function small_blueprint()
  local s = stack_blueprint()
  s.set_blueprint_entities({ { entity_number = 1, name = "wooden-chest", position = { 0.5, 0.5 } } })
  return s
end

local function icon_types()
  local signals = {
    { "item", { type = "item", name = "iron-plate" } },
    { "item-quality", { type = "item", name = "iron-plate", quality = "legendary" } },
    { "fluid", { type = "fluid", name = "water" } },
    { "virtual", { type = "virtual", name = "signal-A" } },
    { "virtual-everything", { type = "virtual", name = "signal-everything" } },
    { "entity", { type = "entity", name = "small-biter" } },
    { "recipe", { type = "recipe", name = "iron-gear-wheel" } },
    { "space-location", { type = "space-location", name = "gleba" } },
    { "asteroid-chunk", { type = "asteroid-chunk", name = "metallic-asteroid-chunk" } },
    { "quality", { type = "quality", name = "rare" } },
    { "item-parameter", { type = "item", name = "parameter-0" } },
  }
  for _, sig in ipairs(signals) do
    local s = small_blueprint()
    local ok, err = pcall(function() s.preview_icons = { { index = 1, signal = sig[2] } } end)
    local back = s.preview_icons
    local okx, text = pcall(s.export_stack)
    log("ICONTYPE " .. sig[1] .. " " .. json({ set = ok, err = (not ok) and tostring(err) or nil, back = back or "nil", export = okx and text or nil }))
  end
  -- Gaps: slots 1 and 3.
  local s = small_blueprint()
  local ok, err = pcall(function() s.preview_icons = { { index = 1, signal = { type = "item", name = "iron-plate" } }, { index = 3, signal = { type = "item", name = "copper-plate" } } } end)
  local okx, text = pcall(s.export_stack)
  log("ICONTYPE gaps-1-3 " .. json({ set = ok, err = (not ok) and tostring(err) or nil, back = s.preview_icons or "nil", export = okx and text or nil }))
end

local function labels()
  for _, n in ipairs({ 0, 1, 199, 200, 201, 500, 1000, 5000 }) do
    local s = small_blueprint()
    s.label = "start"
    local ok, err = pcall(function() s.label = string.rep("a", n) end)
    log("LABEL " .. n .. " " .. json({ set = ok, err = (not ok) and tostring(err) or nil, length = s.label and #s.label or "nil" }))
  end
  local s = small_blueprint()
  for _, n in ipairs({ 500, 5000, 50000 }) do
    local ok, err = pcall(function() s.blueprint_description = string.rep("d", n) end)
    log("DESCRIPTION " .. n .. " " .. json({ set = ok, err = (not ok) and tostring(err) or nil, length = s.blueprint_description and #s.blueprint_description or "nil" }))
  end
end

-- ---- Key order (§1) ----

local function key_orders()
  -- A blueprint with every field: a pole pair wired, a chest, concrete, description, grid, absolute, icons.
  local x, y = 200, 40
  create({ name = "small-electric-pole", position = { x + 0.5, y + 0.5 } })
  create({ name = "small-electric-pole", position = { x + 4.5, y + 0.5 } })
  create({ name = "wooden-chest", position = { x + 2.5, y + 2.5 } })
  local t = {}
  for i = 0, 5 do t[#t + 1] = { name = "concrete", position = { x + i, y + 4 } } end
  surface.set_tiles(t)
  local s = stack_blueprint()
  s.create_blueprint({ surface = surface, force = "player", area = { { x, y }, { x + 6, y + 5 } }, always_include_tiles = true })
  s.label = "Keys"
  s.blueprint_description = "A description."
  s.blueprint_snap_to_grid = { 6, 6 }
  s.blueprint_absolute_snapping = true
  s.blueprint_position_relative_to_grid = { 1, 2 }
  s.preview_icons = { { index = 1, signal = { type = "item", name = "wooden-chest" } }, { index = 2, signal = { type = "virtual", name = "signal-A" } } }
  log("ITEM blueprint-all " .. s.export_stack())
  -- Relative: absolute off.
  s.blueprint_absolute_snapping = false
  log("ITEM blueprint-relative " .. s.export_stack())
  local saved = s.export_stack()
  -- A book with label, description, icons, and the blueprint.
  local b = scratch[1]
  b.set_stack({ name = "blueprint-book" })
  b.label = "Book keys"
  b.blueprint_description = "A book's description."
  b.preview_icons = { { index = 1, signal = { type = "item", name = "iron-chest" } } }
  local inner = game.create_inventory(1)
  inner[1].import_stack(saved)
  b.get_inventory(defines.inventory.item_main).insert(inner[1])
  inner.destroy()
  log("ITEM book-all " .. b.export_stack())
  -- Planners with label and icons (the API has no planner description).
  for _, name in ipairs({ "deconstruction-planner", "upgrade-planner" }) do
    local p = scratch[1]
    p.set_stack({ name = name })
    p.label = "Planner keys"
    local ok, err = pcall(function() p.preview_icons = { { index = 1, signal = { type = "item", name = "iron-chest" } } } end)
    if not ok then log("ERR planner icons " .. name .. " " .. tostring(err)) end
    if name == "deconstruction-planner" then p.set_entity_filter(1, { name = "wooden-chest" }) end
    log("ITEM " .. name .. "-all " .. p.export_stack())
  end
end

-- ---- Placing (§4.3) ----

local function placed(list)
  local min_x, min_y, rails = math.huge, math.huge, {}
  for _, e in pairs(list or {}) do
    if e.valid then
      local box = e.bounding_box
      min_x = math.min(min_x, box.left_top.x); min_y = math.min(min_y, box.left_top.y)
      local name = e.name == "entity-ghost" and e.ghost_name or e.name
      if name == "straight-rail" and #rails < 4 then rails[#rails + 1] = { e.position.x, e.position.y, e.direction } end
    end
  end
  return min_x, min_y, rails
end

local function clear(list)
  for _, e in pairs(list or {}) do if e.valid then e.destroy() end end
  for _, e in pairs(surface.find_entities_filtered({ area = AREA, type = { "entity-ghost", "tile-ghost" } })) do e.destroy() end
end

local function place(label, s, position, direction)
  local ok, built = pcall(s.build_blueprint, { surface = surface, force = "player", position = position, direction = direction or defines.direction.north,
    build_mode = defines.build_mode.forced, skip_fog_of_war = false })
  if not ok then log("PLACE " .. label .. " ERR " .. tostring(built)); return end
  local min_x, min_y, rails = placed(built)
  log("PLACE " .. label .. " " .. json({ at = position, dir = direction or 0, built = #built, left = min_x, top = min_y, rails = rails }))
  clear(built)
end

local function square_blueprint()
  local s = stack_blueprint()
  local list = {}
  for gx = 0, 3 do for gy = 0, 3 do if gx == 0 or gy == 0 or gx == 3 or gy == 3 then
    list[#list + 1] = { entity_number = #list + 1, name = "stone-wall", position = { gx + 0.5, gy + 0.5 } }
  end end end
  s.set_blueprint_entities(list)
  return s
end

local function placing()
  local positions = { { 10.3, 7.8 }, { 13.9, 7.8 }, { -3.2, 20.6 }, { 0, 0 } }
  -- The absolute 4x4 with offset 1,1, as the earlier session placed by hand (tiles 1..4 mod 4).
  local s = square_blueprint()
  s.blueprint_snap_to_grid = { 4, 4 }
  s.blueprint_absolute_snapping = true
  s.blueprint_position_relative_to_grid = { 1, 1 }
  log("ITEM absolute-4x4 " .. s.export_stack())
  for _, p in ipairs(positions) do place("absolute-4x4", s, p) end
  for _, d in ipairs({ 4, 8, 12 }) do place("absolute-4x4", s, { 10.3, 7.8 }, d) end
  -- Relative 4x4.
  s.blueprint_absolute_snapping = false
  for _, p in ipairs(positions) do place("relative-4x4", s, p) end
  -- An odd cell, 3x5, relative and absolute (2,1), turned.
  local o = stack_blueprint()
  o.set_blueprint_entities({ { entity_number = 1, name = "wooden-chest", position = { 0.5, 0.5 } }, { entity_number = 2, name = "iron-chest", position = { 2.5, 4.5 } } })
  o.blueprint_snap_to_grid = { 3, 5 }
  log("ITEM relative-3x5 " .. o.export_stack())
  for _, d in ipairs({ 0, 4, 8, 12 }) do place("relative-3x5", o, { 10.3, 7.8 }, d) end
  o.blueprint_absolute_snapping = true
  o.blueprint_position_relative_to_grid = { 2, 1 }
  for _, d in ipairs({ 0, 4, 8, 12 }) do place("absolute-3x5-off-2-1", o, { 10.3, 7.8 }, d) end
  -- Rails on an odd-offset absolute grid, as Basic Block: a 6x4 cell, offset 1,1, a straight rail at 1,1 and a chest.
  local r = stack_blueprint()
  r.set_blueprint_entities({ { entity_number = 1, name = "straight-rail", position = { 1, 1 }, direction = 4 }, { entity_number = 2, name = "wooden-chest", position = { 4.5, 2.5 } } })
  r.blueprint_snap_to_grid = { 6, 4 }
  r.blueprint_absolute_snapping = true
  r.blueprint_position_relative_to_grid = { 1, 1 }
  log("ITEM rail-6x4-off-1-1 " .. r.export_stack())
  for _, p in ipairs(positions) do place("rail-6x4-off-1-1", r, p) end
  for _, d in ipairs({ 4, 8, 12 }) do place("rail-6x4-off-1-1", r, { 10.3, 7.8 }, d) end
  -- Basic Block itself.
  if BP.basic then
    local b = scratch[1]
    local result = b.import_stack(BP.basic)
    log("NOTE basic-import " .. tostring(result))
    for _, p in ipairs({ { 0, 0 }, { 50.3, 20.8 }, { 117, 3 } }) do place("basic-block", b, p) end
    place("basic-block", b, { 50.3, 20.8 }, 4)
  end
end

-- ---- Hands: items and the panel ----

local function blueprint_of(player, area, label)
  local s = player.get_main_inventory().find_empty_stack()
  s.set_stack({ name = "blueprint" })
  s.create_blueprint({ surface = surface, force = "player", area = area, include_modules = true })
  s.label = label
  return s
end

local CREATED = {}

local function items(player)
  -- A 9x14 setup like the earlier session's, built at -40,-40 (its creation place, for the absolute default).
  local x, y = -40, -40
  row("transport-belt", 6, x, y, 1); row("inserter", 5, x, y + 2, 2); row("wooden-chest", 4, x, y + 4, 2)
  row("small-electric-pole", 3, x, y + 6, 3); row("pipe", 2, x, y + 8, 2); create({ name = "assembling-machine-1", position = { x + 2, y + 12 } })
  for _, label in ipairs({ "Tick only", "Tick then Absolute", "Shift click" }) do
    blueprint_of(player, { { -42, -42 }, { -20, -24 } }, label)
  end
  CREATED.setup = { { -42, -42 }, { -20, -24 } }
  -- The absolute 4x4 for the hand keys.
  for gx = 0, 3 do for gy = 0, 3 do if gx == 0 or gy == 0 or gx == 3 or gy == 3 then create({ name = "stone-wall", position = { 20.5 + gx, -39.5 + gy } }) end end end
  local k = blueprint_of(player, { { 20, -40 }, { 24, -36 } }, "Keys test")
  k.blueprint_snap_to_grid = { 4, 4 }
  k.blueprint_absolute_snapping = true
  k.blueprint_position_relative_to_grid = { 1, 1 }
  -- Modules: an assembler 2 with 2 speed modules and a beacon with 2.
  local a = create({ name = "assembling-machine-2", position = { 2.5, -39.5 } })
  a.set_recipe("iron-gear-wheel")
  a.get_module_inventory().insert({ name = "speed-module", count = 2 })
  local bc = create({ name = "beacon", position = { 7.5, -39.5 } })
  bc.get_module_inventory().insert({ name = "efficiency-module", count = 2 })
  blueprint_of(player, { { 0, -42 }, { 10, -37 } }, "Modules test")
  local p = player.get_main_inventory().find_empty_stack()
  p.set_stack({ name = "deconstruction-planner" })
  p.label = "Planner test"
end

local function export_items(player)
  local inv = player.get_main_inventory()
  for i = 1, #inv do
    local s = inv[i]
    if s.valid_for_read and (s.is_blueprint or s.is_blueprint_book or s.is_deconstruction_item or s.is_upgrade_item) then
      local info = {}
      if s.is_blueprint and s.is_blueprint_setup() then
        info = { snap = s.blueprint_snap_to_grid or "nil", absolute = s.blueprint_absolute_snapping, offset = s.blueprint_position_relative_to_grid or "nil" }
      end
      local ok, text = pcall(s.export_stack)
      log("ITEM " .. (s.label or s.name):gsub(" ", "_") .. " " .. json(info) .. " " .. (ok and text or ("failed: " .. tostring(text))))
    end
  end
end

script.on_event(defines.events.on_built_entity, function(e)
  local entity = e.entity
  if not (entity and entity.valid) then return end
  local name = entity.name == "entity-ghost" and entity.ghost_name or entity.name
  log("BUILT " .. name .. " at " .. entity.position.x .. "," .. entity.position.y)
end)

local STEPS = {
  "[font=default-bold]Blueprint setup check[/font]: your inventory holds the test items. Screenshots go to the screenshots folder.",
  "1. Right-click [font=default-bold]Tick only[/font]. Tick Snap to grid, change nothing else. Screenshot (setup-grid). Press Save blueprint.",
  "2. Right-click [font=default-bold]Tick then Absolute[/font]. Tick Snap to grid, then choose Absolute. Press Save blueprint.",
  "3. Right-click [font=default-bold]Shift click[/font]. Tick Snap to grid. Shift+left click in the preview, about 2 tiles right of the",
  "    green frame's top-left corner. Screenshot (setup-shift). Press Save blueprint, right-click it again, screenshot (setup-reopen), close.",
  "4. Settings > Controls: search \"snap\" and \"absolute grid\". Write the keys below.",
  "5. Take [font=default-bold]Keys test[/font] in hand. Press the snap toggle key once (read the message it shows), and the",
  "    \"move absolute grid right\" key once. Place it once on empty ground. Put it back in the inventory. Write what the messages said.",
  "6. Right-click [font=default-bold]Modules test[/font]: screenshot its window (components-modules).",
  "7. Right-click [font=default-bold]Planner test[/font], click the pencil by its name: screenshot (planner-edit).",
  "8. Press Done, then close the game (no need to save).",
}

local function show_panel(player)
  if player.gui.left.bpd_c then player.gui.left.bpd_c.destroy() end
  local frame = player.gui.left.add({ type = "frame", name = "bpd_c", direction = "vertical", caption = "Blueprint Designer: blueprint setup check" })
  for _, t in ipairs(STEPS) do frame.add({ type = "label", caption = t }) end
  frame.add({ type = "label", caption = "Step 4, the keys:" })
  frame.add({ type = "text-box", name = "bpd_keys" }).style.size = { 560, 40 }
  frame.add({ type = "label", caption = "Step 5, the messages, and where it landed:" })
  frame.add({ type = "text-box", name = "bpd_hand" }).style.size = { 560, 40 }
  frame.add({ type = "label", caption = "Anything else:" })
  frame.add({ type = "text-box", name = "bpd_other" }).style.size = { 560, 40 }
  frame.add({ type = "button", name = "bpd_done", caption = "Done: save my answers" })
end

script.on_event(defines.events.on_gui_click, function(e)
  if e.element.name ~= "bpd_done" then return end
  local player = game.get_player(e.player_index)
  local frame = player and player.gui.left.bpd_c
  if not frame then return end
  for _, k in ipairs({ "keys", "hand", "other" }) do log("NOTE " .. k .. " " .. (frame["bpd_" .. k].text or ""):gsub("\n", " / ")) end
  try("export", export_items, player)
  helpers.write_file(OUT .. "done.txt", "done", false)
  player.print("Answers saved. You can close the game (no need to save).")
end)

-- ---- Phases ----

script.on_event(defines.events.on_tick, function(e)
  if e.tick == 30 then
    game.forces.player.research_all_technologies()
    scratch = game.create_inventory(1)
    try("god", function() game.players[1].set_controller({ type = defines.controllers.god }) end)
    try("prepare", prepare)
  elseif e.tick == 60 then
    if BP.hands then
      local player = game.players[1]
      try("items", items, player)
      log("NOTE created " .. json(CREATED))
      try("panel", show_panel, player)
      player.teleport({ 0, -30 }, surface)
    else
      try("default icons", default_icons)
      try("icon types", icon_types)
      try("labels", labels)
      try("key orders", key_orders)
      try("placing", placing)
      helpers.write_file(OUT .. "done.txt", "done", false)
    end
  end
end)
