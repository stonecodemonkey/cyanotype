-- Blueprint Designer planner probe (development use only; toolbar-design §6 step 2).
-- Makes a deconstruction planner and an upgrade planner with every setting changed, exports each with the
-- game's own export_stack, and tries mappings the API's rule says the game refuses. Writes, under
-- script-output/planner-probe/:
--   results.txt  what each step did (ok, or the error), the filter and mapper counts
--   strings.txt  one exported string a line: "name<TAB>string"
--   done.txt     written last

local OUT = "planner-probe/"
local lines, strings = {}, {}

local function log(text) lines[#lines + 1] = text end

local function try(what, fn)
  local ok, err = pcall(fn)
  log(string.format("%-58s %s", what, ok and "ok" or ("ERROR: " .. tostring(err))))
  return ok
end

local function export(name, stack)
  local ok, s = pcall(stack.export_stack)
  if ok and s then strings[#strings + 1] = name .. "\t" .. s end
  log(string.format("%-58s %s", "export " .. name, ok and (#s .. " characters") or ("ERROR: " .. tostring(s))))
end

local function new_stack(inventory, item)
  inventory.insert({name = item})
  for i = 1, #inventory do
    local s = inventory[i]
    if s.valid_for_read and s.name == item and not s.label then return s end
  end
end

local function probe()
  local inv = game.create_inventory(20)

  -- A fresh deconstruction planner, as the game's button gives it.
  local fresh = new_stack(inv, "deconstruction-planner")
  log("deconstruction entity_filter_count " .. tostring(fresh.entity_filter_count) .. ", tile_filter_count " .. tostring(fresh.tile_filter_count))
  export("deconstruction-fresh", fresh)

  -- Every setting changed.
  local d = new_stack(inv, "deconstruction-planner")
  try("decon label", function() d.label = "Probe deconstruction" end)
  try("decon planner_description", function() d.planner_description = "A description" end)
  try("decon preview_icons", function() d.preview_icons = {{index = 1, signal = {type = "item", name = "iron-chest"}}} end)
  try("decon entity_filter_mode blacklist", function() d.entity_filter_mode = defines.deconstruction_item.entity_filter_mode.blacklist end)
  try("decon set_entity_filter(1, wooden-chest)", function() d.set_entity_filter(1, "wooden-chest") end)
  try("decon set_entity_filter(2, {name, quality=rare, comparator=>=})", function()
    d.set_entity_filter(2, {name = "assembling-machine-1", quality = "rare", comparator = ">="})
  end)
  try("decon set_entity_filter(last, transport-belt)", function() d.set_entity_filter(d.entity_filter_count, "transport-belt") end)
  try("decon tile_filter_mode blacklist", function() d.tile_filter_mode = defines.deconstruction_item.tile_filter_mode.blacklist end)
  try("decon set_tile_filter(1, stone-path)", function() d.set_tile_filter(1, "stone-path") end)
  try("decon set_tile_filter(3, concrete)", function() d.set_tile_filter(3, "concrete") end)
  try("decon tile_selection_mode only", function() d.tile_selection_mode = defines.deconstruction_item.tile_selection_mode.only end)
  try("decon trees_and_rocks_only", function() d.trees_and_rocks_only = true end)
  export("deconstruction-all", d)

  -- Each tile selection mode on its own, to read their numbers in the string.
  for name, mode in pairs(defines.deconstruction_item.tile_selection_mode) do
    local t = new_stack(inv, "deconstruction-planner")
    t.tile_selection_mode = mode
    export("deconstruction-tiles-" .. name, t)
    t.clear()
  end

  -- A fresh upgrade planner.
  local ufresh = new_stack(inv, "upgrade-planner")
  log("upgrade mapper_count " .. tostring(ufresh.mapper_count))
  export("upgrade-fresh", ufresh)

  -- Mappings: allowed, quality, modules, and two the rule says the game refuses.
  local u = new_stack(inv, "upgrade-planner")
  try("upgrade label", function() u.label = "Probe upgrade" end)
  try("upgrade planner_description", function() u.planner_description = "A description" end)
  try("upgrade preview_icons", function() u.preview_icons = {{index = 1, signal = {type = "item", name = "fast-inserter"}}} end)
  local function map(index, from, to, what)
    try("upgrade " .. index .. " " .. what .. " from", function() u.set_mapper(index, "from", from) end)
    try("upgrade " .. index .. " " .. what .. " to", function() u.set_mapper(index, "to", to) end)
  end
  map(1, {type = "entity", name = "transport-belt"}, {type = "entity", name = "fast-transport-belt"}, "belt -> fast belt")
  map(2, {type = "entity", name = "assembling-machine-1", quality = "normal", comparator = "="},
         {type = "entity", name = "assembling-machine-2", quality = "rare"}, "assembler 1 -> 2 (rare)")
  map(3, {type = "entity", name = "locomotive"}, {type = "entity", name = "locomotive", quality = "legendary"}, "locomotive -> legendary")
  map(4, {type = "item", name = "speed-module"}, {type = "item", name = "speed-module-2"}, "speed module -> 2")
  map(5, {type = "entity", name = "stone-wall"}, {type = "entity", name = "gate"}, "wall -> gate (refused?)")
  map(6, {type = "entity", name = "pipe"}, {type = "entity", name = "pipe-to-ground"}, "pipe -> pipe-to-ground (refused?)")
  map(7, {type = "entity", name = "long-handed-inserter"}, {type = "entity", name = "fast-inserter"}, "long-handed -> fast (refused?)")
  map(8, {type = "entity", name = "transport-belt"}, {type = "entity", name = "underground-belt"}, "belt -> underground (refused?)")
  map(9, {type = "entity", name = "small-electric-pole"}, {type = "entity", name = "medium-electric-pole"}, "small -> medium pole")
  map(40, {type = "entity", name = "inserter"}, {type = "entity", name = "fast-inserter"}, "index 40 (past the count)")
  log("upgrade mapper_count after " .. tostring(u.mapper_count))
  for i = 1, 9 do
    local ok, from = pcall(u.get_mapper, i, "from")
    local ok2, to = pcall(u.get_mapper, i, "to")
    log(string.format("read back %d: from %s, to %s", i, ok and serpent.line(from) or "?", ok2 and serpent.line(to) or "?"))
  end
  export("upgrade-all", u)

  helpers.write_file(OUT .. "strings.txt", table.concat(strings, "\n") .. "\n", false)
  helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false)
  helpers.write_file(OUT .. "done.txt", "done\n", false)
end

script.on_event(defines.events.on_tick, function(event)
  if event.tick < 60 then return end
  script.on_event(defines.events.on_tick, nil)
  local ok, err = pcall(probe)
  if not ok then
    log("PROBE FAILED: " .. tostring(err))
    helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false)
    helpers.write_file(OUT .. "done.txt", "failed\n", false)
  end
end)
