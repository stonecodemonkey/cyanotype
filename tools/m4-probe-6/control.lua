-- Blueprint Designer step 6 probe (development use only): m4-design §9 step 6. Run as a scenario (see run.ps1).
-- Three parts, written under script-output/bpd-probe-6/:
--   1. Paste matrix: every source building, set up, is pasted (LuaEntity.copy_settings, the engine's Shift+click)
--      onto every target building, built fresh, and onto its ghost. Each result is exported.
--        results.txt  "BLANK <target> <bp>", "PASTE <source> <target> <bp>", "GPASTE <source> <target> <bp>",
--                     "NOPASTE <source> <target> <error>", "SOURCE <source> <bp>", "ERR ...", "NOTE ..."
--   2. Wires: poles and chests at set spans, wired copper, red and green, screenshotted at 64 px a tile by day.
--        wires.txt    "BP wires <bp>" and each shot's centre; wire-<n>.png
--   3. The Ratio window: a Ratio combinator ghost holding the README's builder script, opened for the player.
--        ratio-ghost.png
--   done.txt written last.

local OUT = "bpd-probe-6/"
local lines = {}
local scratch

local function note(text) lines[#lines + 1] = "NOTE " .. text end
local function try(label, fn)
  local ok, err = pcall(fn)
  if not ok then lines[#lines + 1] = "ERR " .. label .. " " .. tostring(err) end
  return ok
end

local function bp(surface, area)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = area, include_trains = false, include_station_names = true })
  if not stack.is_blueprint_setup() then return "empty" end
  local ok, text = pcall(stack.export_stack)
  return ok and text or ("failed: " .. tostring(text))
end

local function V(name) return { type = "virtual", name = name } end
local function I(name) return { type = "item", name = name, quality = "normal" } end
local COND = { first_signal = V("signal-A"), comparator = ">", constant = 7 }

-- Each source: label, prototype, setup(entity). Set through the API as a player would set it.
local SOURCES = {
  { "assembler-gear", "assembling-machine-2", function(e)
      e.set_recipe("iron-gear-wheel")
      e.get_module_inventory().insert({ name = "speed-module", count = 2 })
    end },
  { "assembler3-circuit", "assembling-machine-3", function(e) e.set_recipe("electronic-circuit") end },
  { "assembler-empty", "assembling-machine-2", nil },
  { "chemical-plant", "chemical-plant", function(e) e.set_recipe("plastic-bar") end },
  { "refinery", "oil-refinery", function(e) e.set_recipe("advanced-oil-processing") end },
  { "foundry", "foundry", function(e) e.set_recipe("casting-iron") end },
  { "furnace", "electric-furnace", nil },
  { "requester", "requester-chest", function(e)
      local s = e.get_logistic_point(defines.logistic_member_index.logistic_container).get_section(1)
      s.set_slot(1, { value = I("iron-plate"), min = 50 })
      e.request_from_buffers = true
    end },
  { "buffer", "buffer-chest", function(e)
      e.get_logistic_point(defines.logistic_member_index.logistic_container).get_section(1).set_slot(1, { value = I("copper-plate"), min = 20 })
    end },
  { "storage-filter", "storage-chest", function(e) e.set_filter(1, "iron-gear-wheel") end },
  { "iron-chest-bar", "iron-chest", function(e) e.get_inventory(defines.inventory.chest).set_bar(5) end },
  { "passive-bar", "passive-provider-chest", function(e) e.get_inventory(defines.inventory.chest).set_bar(3) end },
  { "inserter-filter", "fast-inserter", function(e)
      e.use_filters = true
      e.set_filter(1, "iron-plate")
      e.inserter_stack_size_override = 2
      e.get_or_create_control_behavior().circuit_condition = COND
    end },
  { "long-inserter", "long-handed-inserter", function(e) e.get_or_create_control_behavior().circuit_condition = COND end },
  { "belt", "transport-belt", function(e)
      local cb = e.get_or_create_control_behavior()
      cb.circuit_enable_disable = true
      cb.circuit_condition = COND
    end },
  { "splitter", "splitter", function(e)
      e.splitter_input_priority = "left"
      e.splitter_output_priority = "right"
      e.splitter_filter = I("iron-plate")
    end },
  { "constant", "constant-combinator", function(e)
      e.get_or_create_control_behavior().get_section(1).set_slot(1, { value = I("iron-plate"), min = 10 })
    end },
  { "arithmetic", "arithmetic-combinator", function(e)
      e.get_or_create_control_behavior().parameters = { first_signal = V("signal-A"), operation = "+", second_constant = 5, output_signal = V("signal-B") }
    end },
  { "decider", "decider-combinator", function(e)
      e.get_or_create_control_behavior().parameters = {
        conditions = { { first_signal = V("signal-A"), comparator = ">", constant = 5 } },
        outputs = { { signal = V("signal-C"), copy_count_from_input = false, constant = 3 } },
      }
    end },
  { "selector", "selector-combinator", function(e)
      e.get_or_create_control_behavior().parameters = { operation = "count", count_signal = V("signal-C") }
    end },
  { "speaker", "programmable-speaker", function(e)
      e.parameters = { playback_volume = 0.5, playback_mode = "surface", allow_polyphony = true, volume_controlled_by_signal = false }
      e.alert_parameters = { show_alert = true, show_on_map = false, icon_signal_id = V("signal-A"), alert_message = "Probe alert" }
    end },
  { "display", "display-panel", function(e)
      e.display_panel_text = "Probe text"
      e.display_panel_icon = V("signal-A")
    end },
  { "lamp", "small-lamp", function(e)
      e.color = { r = 1, g = 0, b = 0 }
      e.always_on = true
    end },
  { "train-stop", "train-stop", function(e)
      e.backer_name = "Probe stop"
      e.trains_limit = 2
      e.color = { r = 0, g = 1, b = 0 }
    end },
  { "roboport", "roboport", function(e)
      local cb = e.get_or_create_control_behavior()
      cb.read_robot_stats = true
    end },
  { "power-switch", "power-switch", function(e) e.power_switch_state = true end },
  { "pump", "pump", function(e) e.get_or_create_control_behavior().circuit_condition = COND end },
  { "offshore-pump", "offshore-pump", function(e) e.get_or_create_control_behavior().circuit_condition = COND end },
  { "drill", "electric-mining-drill", function(e) e.get_or_create_control_behavior().circuit_enable_disable = true end },
  { "storage-tank", "storage-tank", function(e) e.get_or_create_control_behavior().read_temperature = true end },
  { "gun-turret", "gun-turret", function(e) e.set_priority_target(1, "small-biter") end },
  { "artillery", "artillery-turret", function(e) e.artillery_auto_targeting = false end },
  { "radar", "radar", nil },
  { "lab", "lab", nil },
  { "silo", "rocket-silo", function(e) e.auto_launch = true end },
  { "agricultural-tower", "agricultural-tower", nil },
  { "ratio-combinator", "ratio-combinator", nil },
  { "ratio-billboard", "ratio-billboard-medium", nil },
}

-- Every source's prototype, and some more, is a target.
local TARGETS = {}
do
  local seen = {}
  for _, s in ipairs(SOURCES) do
    if not seen[s[2]] then seen[s[2]] = true; TARGETS[#TARGETS + 1] = s[2] end
  end
  for _, extra in ipairs({ "assembling-machine-1", "stone-furnace", "steel-furnace", "recycler", "biochamber",
    "electromagnetic-plant", "cryogenic-plant", "centrifuge", "active-provider-chest", "wooden-chest", "steel-chest",
    "infinity-chest", "inserter", "bulk-inserter", "stack-inserter", "filter-inserter", "fast-transport-belt",
    "underground-belt", "fast-splitter", "rail-signal", "rail-chain-signal", "accumulator", "laser-turret",
    "flamethrower-turret", "rocket-turret", "small-electric-pole", "heat-interface", "electric-energy-interface",
    "infinity-pipe", "pipe", "loader", "ratio-billboard-large" }) do
    if prototypes.entity[extra] and not seen[extra] then seen[extra] = true; TARGETS[#TARGETS + 1] = extra end
  end
end

local TARGET_AT = { 0, 0 }
local function clear(s, area)
  for _, e in pairs(s.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
end

local function place(s, name, position, ghost)
  local spec = { name = name, position = position, force = "player", direction = defines.direction.north, raise_built = true }
  if ghost then spec = { name = "entity-ghost", inner_name = name, position = position, force = "player", direction = defines.direction.north } end
  if name == "offshore-pump" and not ghost then
    -- An offshore pump needs water in front of it.
    s.set_tiles({ { name = "water", position = { position[1], position[2] - 1 } }, { name = "water", position = { position[1] - 1, position[2] - 1 } } })
  end
  return s.create_entity(spec)
end

local function matrix(s)
  local area = { { TARGET_AT[1] - 7, TARGET_AT[2] - 7 }, { TARGET_AT[1] + 7, TARGET_AT[2] + 7 } }
  -- Sources in a row far from the target spot.
  local sources = {}
  local x = -200
  for _, src in ipairs(SOURCES) do
    local label, name, setup = src[1], src[2], src[3]
    if prototypes.entity[name] then
      try("source " .. label, function()
        local e = place(s, name, { x, -60 })
        if not e then error("could not place") end
        if setup then try("setup " .. label, function() setup(e) end) end
        lines[#lines + 1] = "SOURCE " .. label .. " " .. bp(s, { { x - 6, -66 }, { x + 6, -54 } })
        sources[#sources + 1] = { label = label, entity = e }
      end)
    else
      note("no prototype " .. name)
    end
    x = x + 14
  end
  for _, target in ipairs(TARGETS) do
    clear(s, area)
    try("blank " .. target, function()
      local t = place(s, target, TARGET_AT)
      if not t then error("could not place") end
      lines[#lines + 1] = "BLANK " .. target .. " " .. bp(s, area)
    end)
    for _, src in ipairs(sources) do
      for _, ghost in ipairs({ false, true }) do
        clear(s, area)
        local t = place(s, target, TARGET_AT, ghost)
        if t then
          local ok, err = pcall(function() return t.copy_settings(src.entity) end)
          if ok then
            lines[#lines + 1] = (ghost and "GPASTE " or "PASTE ") .. src.label .. " " .. target .. " " .. bp(s, area)
          else
            lines[#lines + 1] = "NOPASTE " .. src.label .. " " .. target .. (ghost and " ghost " or " ") .. tostring(err):gsub("\n", " ")
          end
        else
          note("could not place target " .. target .. (ghost and " ghost" or ""))
        end
      end
    end
  end
  clear(s, area)
end

-- Wires: each run is a pair of ends, a span and a direction, in its own strip.
local WIRE_RUNS = {
  { "small-electric-pole", { 2, 0 } }, { "small-electric-pole", { 4, 0 } }, { "small-electric-pole", { 7, 0 } },
  { "small-electric-pole", { 0, 7 } }, { "small-electric-pole", { 5, 5 } },
  { "medium-electric-pole", { 9, 0 } }, { "medium-electric-pole", { 0, 9 } }, { "medium-electric-pole", { 6, -6 } },
  { "big-electric-pole", { 30, 0 } }, { "big-electric-pole", { 0, 30 } }, { "big-electric-pole", { 20, 20 } },
  { "substation", { 18, 0 } }, { "substation", { 0, 18 } },
  { "iron-chest", { 5, 0 }, "red" }, { "iron-chest", { 9, 0 }, "green" }, { "iron-chest", { 0, 6 }, "red" },
  { "constant-combinator", { 6, 2 }, "red" },
}
local shots = {}

local function wires(s)
  local wl = {}
  local y = 150
  for i, run in ipairs(WIRE_RUNS) do
    local name, d, colour = run[1], run[2], run[3]
    try("wire " .. i, function()
      local a = s.create_entity({ name = name, position = { 0.5, y + 0.5 }, force = "player" })
      local b = s.create_entity({ name = name, position = { 0.5 + d[1], y + 0.5 + d[2] }, force = "player" })
      if a.type == "electric-pole" then
        -- Poles wire copper on their own; add red and green on the shorter runs to see all three.
        local copper = defines.wire_connector_id.pole_copper
        a.get_wire_connector(copper, true).connect_to(b.get_wire_connector(copper, true), false, defines.wire_origin.player)
        if d[1] + d[2] <= 9 then
          for _, id in ipairs({ defines.wire_connector_id.circuit_red, defines.wire_connector_id.circuit_green }) do
            a.get_wire_connector(id, true).connect_to(b.get_wire_connector(id, true), false, defines.wire_origin.player)
          end
        end
      else
        local id = colour == "green" and defines.wire_connector_id.circuit_green or defines.wire_connector_id.circuit_red
        a.get_wire_connector(id, true).connect_to(b.get_wire_connector(id, true), false, defines.wire_origin.player)
      end
      local cx, cy = 0.5 + d[1] / 2, y + 0.5 + d[2] / 2
      local span = math.max(math.abs(d[1]), math.abs(d[2])) + 8
      shots[#shots + 1] = { path = OUT .. "wire-" .. i .. ".png", position = { cx, cy }, size = span }
      wl[#wl + 1] = string.format("SHOT wire-%d %s span %d,%d centre %.2f,%.2f", i, name, d[1], d[2], cx, cy)
    end)
    y = y + math.max(math.abs(d[2]), 0) + 12
  end
  wl[#wl + 1] = "BP wires " .. bp(s, { { -10, 140 }, { 40, y + 10 } })
  helpers.write_file(OUT .. "wires.txt", table.concat(wl, "\n") .. "\n", false)
end

local RATIO = [[input chest = red_in

let n     = chest[#ratio-combinator]
let build = latch(on: n < 10, off: n >= 50)

out #ratio-combinator = 1 when build
show "In chest" n
show "Building" build
]]

local ratio_ghost
local phase = 0
local function finish(player)
  if phase == 0 then
    for _, shot in ipairs(shots) do
      game.take_screenshot({ surface = game.surfaces.nauvis, position = shot.position, zoom = 2,
        resolution = { math.min(shot.size * 64, 4096), math.min(shot.size * 64, 4096) }, path = shot.path,
        show_gui = false, show_entity_info = false, anti_alias = true, daytime = 0 })
    end
  elseif phase == 1 then
    if player and ratio_ghost and ratio_ghost.valid then player.opened = ratio_ghost end
  elseif phase == 3 then
    if player and player.opened then
      game.take_screenshot({ player = player, show_gui = true, path = OUT .. "ratio-ghost.png", anti_alias = true })
    else
      note("the Ratio window didn't open")
    end
  elseif phase == 5 then
    if player then player.opened = nil end
    return true
  end
  phase = phase + 1
  return false
end

script.on_event(defines.events.on_tick, function(event)
  local player = game.players[1]
  if event.tick == 30 then
    game.forces.player.research_all_technologies()
    scratch = game.create_inventory(1)
  elseif event.tick == 60 then
    local s = game.surfaces.nauvis
    s.always_day = true
    try("prepare", function()
      s.request_to_generate_chunks({ 0, 0 }, 16)
      s.force_generate_chunk_requests()
      local box = { { -220, -80 }, { 420, 520 } }
      clear(s, box)
      s.destroy_decoratives({ area = box })
      local tiles = {}
      for tx = -220, 420 do for ty = -80, 520 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { tx, ty } } end end
      s.set_tiles(tiles)
    end)
    try("matrix", function() matrix(s) end)
    try("wires", function() wires(s) end)
    try("ratio", function()
      ratio_ghost = s.create_entity({ name = "entity-ghost", inner_name = "ratio-combinator", position = { 300.5, 300 }, force = "player",
        tags = { ratio_source = RATIO } })
    end)
    helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false)
    if player then
      try("god", function() player.set_controller({ type = defines.controllers.god }) end)
      player.teleport({ 300, 290 })
    end
  elseif event.tick > 90 then
    if finish(player) then
      helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false)
      helpers.write_file(OUT .. "done.txt", "done\n", false)
      script.on_event(defines.events.on_tick, nil)
    end
  end
end)
