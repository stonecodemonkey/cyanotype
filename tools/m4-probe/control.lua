-- Blueprint Designer M4 probe (development use only): the unattended export run of m4-design §7 B
-- and m4-design-space §6 B. Run as a scenario (see run.ps1). Each case is built on its own patch of
-- ground, set up through the API, then blueprinted; the game's own export string is written, so
-- what the game writes is read from the game, not guessed. Writes under script-output/bpd-probe/:
--   results.txt  one line per finding ("NOTE ...") or blueprint ("BP <case> <export string>")
--   done.txt     written last, so the runner knows it can stop the game
-- Every case runs in a pcall: one that fails is reported ("ERR ...") and the rest go on.

local OUT = "bpd-probe/"
local lines = {}
local function note(text) lines[#lines + 1] = "NOTE " .. text end

local scratch -- a script inventory holding the blueprint used to export each case

local function export(case, surface, area)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = area,
                           include_station_names = true, include_trains = true })
  local ok, text = pcall(stack.export_stack)
  lines[#lines + 1] = "BP " .. case .. " " .. (ok and text or ("failed: " .. tostring(text)))
end

local function run(case, fn)
  local ok, err = pcall(fn)
  if not ok then lines[#lines + 1] = "ERR " .. case .. " " .. tostring(err) end
end

local function area(x, y, r) r = r or 6; return { { x - r, y - r }, { x + r, y + r } } end

local function red(a, b)
  return a.get_wire_connector(defines.wire_connector_id.circuit_red, true)
      .connect_to(b.get_wire_connector(defines.wire_connector_id.circuit_red, true), false, defines.wire_origin.player)
end

local function unred(a, b)
  return a.get_wire_connector(defines.wire_connector_id.circuit_red, true)
      .disconnect_from(b.get_wire_connector(defines.wire_connector_id.circuit_red, true), defines.wire_origin.player)
end

-- ---- Ground: a cleared strip of lab tiles on Nauvis (lab tiles never go into a blueprint) ----

local function prepare(s)
  s.request_to_generate_chunks({ 0, 0 }, 12)
  s.force_generate_chunk_requests()
  local box = { { -40, -40 }, { 600, 60 } }
  for _, e in pairs(s.find_entities(box)) do
    if e.valid and e.type ~= "character" then e.destroy() end
  end
  s.destroy_decoratives({ area = box })
  local tiles = {}
  for x = -40, 600 do for y = -40, 60 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  s.set_tiles(tiles)
end

local function place(s, name, x, y, extra)
  local spec = { name = name, position = { x, y }, force = "player" }
  for k, v in pairs(extra or {}) do spec[k] = v end
  local e = s.create_entity(spec)
  if not e then error("could not place " .. name .. " at " .. x .. "," .. y) end
  return e
end

-- ---- B1: bar ----

local function bar_cases(s)
  local x = 0
  for _, bar in ipairs({ 1, 6, 17 }) do
    run("bar-" .. bar, function()
      local chest = place(s, "iron-chest", x, 0)
      local inv = chest.get_inventory(defines.inventory.chest)
      inv.set_bar(bar)
      note(string.format("bar: iron-chest (%d slots) set_bar(%d) get_bar()=%d", #inv, bar, inv.get_bar()))
      export("bar-set_bar(" .. bar .. ")", s, area(x, 0, 2))
    end)
    x = x + 10
  end
end

-- ---- B2: the last wire taken away ----

local wired = {
  { "inserter", function(e)
      local cb = e.get_or_create_control_behavior()
      cb.circuit_enable_disable = true
      cb.circuit_condition = { first_signal = { type = "item", name = "iron-plate" }, comparator = ">", constant = 5 }
      cb.circuit_read_hand_contents = true
    end },
  { "transport-belt", function(e)
      local cb = e.get_or_create_control_behavior()
      cb.circuit_enable_disable = true
      cb.circuit_condition = { first_signal = { type = "item", name = "iron-plate" }, comparator = "<", constant = 3 }
      cb.read_contents = true
    end },
  { "small-lamp", function(e)
      local cb = e.get_or_create_control_behavior()
      cb.circuit_enable_disable = true
      cb.circuit_condition = { first_signal = { type = "virtual", name = "signal-A" }, comparator = "=", constant = 1 }
      cb.use_colors = true
    end },
  { "assembling-machine-2", function(e)
      e.set_recipe("iron-gear-wheel")
      local cb = e.get_or_create_control_behavior()
      cb.circuit_set_recipe = true
      cb.circuit_read_contents = true
    end },
}

local function wire_cases(s)
  local x = 40
  for _, case in ipairs(wired) do
    local name, setup = case[1], case[2]
    run("wire-" .. name, function()
      local e = place(s, name, x, 0)
      local cc = place(s, "constant-combinator", x + 3, 0)
      red(e, cc)
      setup(e)
      export("wire-" .. name .. "-wired", s, area(x, 0, 2))
      unred(e, cc)
      note(string.format("wire: %s after the last wire was removed: control behavior %s", name,
        e.get_control_behavior() and "still present" or "gone"))
      export("wire-" .. name .. "-last-wire-removed", s, area(x, 0, 2))
    end)
    x = x + 12
  end
end

-- ---- B3 and space B2: request sections ----

local function slot(name, quality, min, max, extra)
  local f = { value = { type = "item", name = name, quality = quality, comparator = "=" }, min = min, max = max }
  for k, v in pairs(extra or {}) do f[k] = v end
  return f
end

local function fill_sections(point, with_space)
  local first = point.add_section()
  first.set_slot(1, slot("iron-plate", "normal", 10, 20))
  first.set_slot(2, slot("copper-plate", "rare", 5, nil))
  first.multiplier = 2
  local grouped = point.add_section("bpd-probe group")
  grouped.set_slot(1, slot("steel-plate", "normal", 7, nil))
  grouped.active = false
  if with_space then
    local space = point.add_section()
    -- one item per slot: a section takes an item once
    local items = { "iron-gear-wheel", "copper-cable", "electronic-circuit" }
    for i, from in ipairs({ "planet", "platforms", "all" }) do
      space.set_slot(i, slot(items[i], "normal", 100, 200,
        { import_from = "nauvis", request_from = from, minimum_delivery_count = 50 }))
    end
  end
end

local function section_cases(s)
  local x = 100
  local list = {
    { "requester-chest", defines.logistic_member_index.logistic_container, function(e) e.request_from_buffers = true end },
    { "buffer-chest", defines.logistic_member_index.logistic_container },
    { "roboport", "requester" },
    { "cargo-landing-pad", defines.logistic_member_index.cargo_landing_pad_requester, nil, true },
  }
  for _, case in ipairs(list) do
    local name, member, extra, space = case[1], case[2], case[3], case[4]
    run("sections-" .. name, function()
      local e = place(s, name, x, 0)
      local point
      if member == "requester" then
        -- a roboport's requests: list every logistic point it has and take the requester
        local points = e.get_logistic_point() or {}
        for index, p in pairs(points) do
          note(string.format("%s logistic point %s: member %s, mode %s", name, tostring(index), tostring(p.logistic_member_index), tostring(p.mode)))
          if p.mode == defines.logistic_mode.requester then point = p end
        end
        point = point or e.get_requester_point()
      else
        point = e.get_logistic_point(member)
      end
      if not point then error("no requester point") end
      fill_sections(point, space)
      if extra then extra(e) end
      export("sections-" .. name, s, area(x, 0, 6))
    end)
    x = x + 16
  end
  run("sections-storage-chest", function()
    local e = place(s, "storage-chest", x, 0)
    e.storage_filter = { name = "iron-plate", quality = "rare" }
    export("sections-storage-chest", s, area(x, 0, 2))
  end)
  x = x + 8
  run("sections-constant-combinator", function()
    local e = place(s, "constant-combinator", x, 0)
    local cb = e.get_or_create_control_behavior()
    local first = cb.add_section()
    first.set_slot(1, { value = { type = "item", name = "iron-plate", quality = "normal", comparator = "=" }, min = 7 })
    first.multiplier = 3
    local grouped = cb.add_section("bpd-probe signals")
    grouped.set_slot(1, { value = { type = "virtual", name = "signal-A" }, min = -4 })
    export("sections-constant-combinator", s, area(x, 0, 2))
  end)
end

-- ---- B4: a wall beside a gate ----

local function wall_cases(s)
  local x = 220
  run("wall-beside-gate", function()
    local wall = place(s, "stone-wall", x, 0)
    place(s, "stone-wall", x, 2)
    place(s, "gate", x, 1, { direction = defines.direction.north })
    local pole = place(s, "medium-electric-pole", x + 3, 0)
    note("wall beside gate: can_wires_reach(pole) = " .. tostring(wall.can_wires_reach(pole)))
    note("wall beside gate: red wire connect_to = " .. tostring(red(wall, pole)))
    local cb = wall.get_control_behavior()
    if cb then
      note("wall beside gate: control behavior output_signal = " .. serpent.line(cb.output_signal)
        .. ", read_sensor = " .. tostring(cb.read_sensor) .. ", open_gate = " .. tostring(cb.open_gate))
    else
      note("wall beside gate: no control behavior after wiring")
    end
    export("wall-beside-gate-wired", s, area(x, 1, 4))
  end)
  run("wall-alone", function()
    local wall = place(s, "stone-wall", x + 12, 0)
    local pole = place(s, "medium-electric-pole", x + 15, 0)
    note("wall alone: can_wires_reach(pole) = " .. tostring(wall.can_wires_reach(pole)))
    note("wall alone: red wire connect_to = " .. tostring(red(wall, pole)))
  end)
end

-- ---- B5: modules that don't suit a new recipe ----

local function module_cases(s)
  local x = 260
  run("modules-built", function()
    local e = place(s, "assembling-machine-3", x, 0)
    e.set_recipe("iron-gear-wheel")
    local modules = e.get_module_inventory()
    note("modules built: inserted " .. modules.insert({ name = "productivity-module-3", count = 4 }) .. " productivity modules for iron-gear-wheel")
    export("modules-built-gear-wheel", s, area(x, 0, 3))
    e.set_recipe("iron-chest")
    note("modules built: after set_recipe(iron-chest) the module inventory holds " .. serpent.line(modules.get_contents()))
    note("modules built: items on the ground near it: " .. #s.find_entities_filtered({ area = area(x, 0, 6), type = "item-entity" }))
    export("modules-built-iron-chest", s, area(x, 0, 3))
  end)
  run("modules-ghost", function()
    local g = place(s, "entity-ghost", x + 12, 0, { inner_name = "assembling-machine-3" })
    g.set_recipe("iron-gear-wheel")
    local inv = defines.inventory.crafter_modules
    g.insert_plan = { { id = { name = "productivity-module-3" },
                        items = { in_inventory = { { inventory = inv, stack = 0 }, { inventory = inv, stack = 1 },
                                                   { inventory = inv, stack = 2 }, { inventory = inv, stack = 3 } } } } }
    note("modules ghost: insert_plan before = " .. serpent.line(g.insert_plan))
    export("modules-ghost-gear-wheel", s, area(x + 12, 0, 3))
    g.set_recipe("iron-chest")
    note("modules ghost: insert_plan after set_recipe(iron-chest) = " .. serpent.line(g.insert_plan))
    export("modules-ghost-iron-chest", s, area(x + 12, 0, 3))
  end)
end

-- ---- B7: robots in a blueprint ----

local function robot_cases(s)
  local x = 300
  run("robots", function()
    place(s, "construction-robot", x, 0)
    place(s, "logistic-robot", x + 2, 0)
    place(s, "iron-chest", x + 4, 0) -- so the blueprint isn't empty either way
    export("robots", s, area(x + 2, 0, 4))
  end)
end

-- ---- Space B1 to B3: the platform hub ----

local platform

local function start_platform()
  run("platform-create", function()
    platform = game.forces.player.create_space_platform({ name = "bpd-probe", planet = "nauvis",
                                                         starter_pack = "space-platform-starter-pack" })
    note("platform: created, apply_starter_pack returned " .. tostring(platform.apply_starter_pack()))
  end)
end

local function hub_cases()
  if not platform or not platform.valid then
    lines[#lines + 1] = "ERR hub no platform"
    return
  end
  local s = platform.surface
  local hub = platform.hub
  if not hub then
    lines[#lines + 1] = "ERR hub the platform has no hub"
    return
  end
  note("hub: at " .. serpent.line(hub.position) .. " on " .. s.name)
  -- B3: the starter pack as the game lays it, before anything is changed
  export("hub-starter-pack", s, area(hub.position.x, hub.position.y, 30))
  -- B2: requests with each request_from, a minimum payload and a maximum
  run("hub-requests", function()
    fill_sections(hub.get_logistic_point(defines.logistic_member_index.space_platform_hub_requester), true)
  end)
  -- B1: a plan, then two blueprints in which the hub gets a different entity number
  run("hub-schedule", function()
    platform.schedule = { current = 1, records = { { station = "nauvis",
      wait_conditions = { { type = "time", compare_type = "and", ticks = 600 } } } } }
  end)
  run("hub-copies", function()
    local h = hub.position
    local before = s.create_entity({ name = "constant-combinator", position = { h.x - 5, h.y - 3 }, force = "player" })
    note("hub copies: a combinator placed before the hub: " .. tostring(before ~= nil))
    export("hub-with-a-combinator-first", s, { { h.x - 7, h.y - 5 }, { h.x + 3, h.y + 3 } })
    export("hub-alone", s, area(h.x, h.y, 3))
  end)
end

-- ---- Running ----

script.on_event(defines.events.on_tick, function(event)
  if event.tick == 30 then
    game.forces.player.research_all_technologies() -- personal logistics, quality and the space age
    scratch = game.create_inventory(1)
    start_platform()
  elseif event.tick == 300 then
    local s = game.surfaces.nauvis
    run("prepare", function() prepare(s) end)
    bar_cases(s)
    wire_cases(s)
    section_cases(s)
    wall_cases(s)
    module_cases(s)
    robot_cases(s)
    hub_cases()
    helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false)
    helpers.write_file(OUT .. "done.txt", "done\n", false)
    script.on_event(defines.events.on_tick, nil)
  end
end)
