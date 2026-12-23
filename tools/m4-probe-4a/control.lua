-- Blueprint Designer step 4 probe (development use only): m4-design §9 step 4. Run as a scenario (see run.ps1).
-- Each building is built on its own patch with a constant combinator beside it and exported three times:
--   plain  (no wire), wired (a red wire to the combinator: what the game adds on a first wire),
--   set    (every circuit option changed through the API: the blueprint's keys and the modes' numbers).
-- Then each building's window is opened for the player and a screenshot taken with the GUI (the circuit panel
-- beside it can't be opened by a script). Writes under script-output/bpd-probe-4a/:
--   results.txt  "BP <type> <stage> <export string>", "ERR ...", "NOTE ..."
--   <name>.png   the window's screenshot
--   done.txt     written last

local OUT = "bpd-probe-4a/"
local lines = {}
local scratch
local built = {}   -- { name, entity } for the screenshots

local function note(text) lines[#lines + 1] = "NOTE " .. text end
local function try(label, fn)
  local ok, err = pcall(fn)
  if not ok then lines[#lines + 1] = "ERR " .. label .. " " .. tostring(err) end
  return ok
end

local function export(name, stage, surface, area)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = area, include_station_names = true })
  local ok, text = pcall(stack.export_stack)
  lines[#lines + 1] = "BP " .. name .. " " .. stage .. " " .. (ok and text or ("failed: " .. tostring(text)))
end

local function V(name) return { type = "virtual", name = name } end
local COND = { first_signal = V("signal-A"), comparator = ">", constant = 5 }

-- Every option each type's control behavior has, changed from its default. Each assignment runs on its own,
-- so one the game refuses is reported and the rest still go in.
local function set_all(e, cb)
  local function s(key, value) try(e.name .. "." .. key, function() cb[key] = value end) end
  local t = e.type
  if t ~= "splitter" and t ~= "accumulator" and t ~= "reactor" and t ~= "heat-pipe" and t ~= "pipe" and t ~= "pipe-to-ground"
      and t ~= "storage-tank" and t ~= "roboport" and t ~= "rocket-silo" and t ~= "wall" and t ~= "rail-signal"
      and t ~= "rail-chain-signal" and t ~= "radar" and t ~= "lab" then
    s("circuit_enable_disable", true); s("circuit_condition", COND)
    s("connect_to_logistic_network", true)
    s("logistic_condition", { first_signal = V("signal-B"), comparator = "<", constant = 7 })
  end
  if t == "furnace" then
    s("circuit_read_contents", true); s("include_in_crafting", false); s("read_fuel", true)
    s("circuit_read_ingredients", true); s("circuit_read_recipe_finished", true); s("circuit_recipe_finished_signal", V("signal-F"))
    s("circuit_read_working", true); s("circuit_working_signal", V("signal-W"))
  elseif t == "splitter" then
    s("set_input_side", true); s("input_left_condition", { first_signal = V("signal-1"), comparator = "<", constant = 1 })
    s("input_right_condition", { first_signal = V("signal-2"), comparator = ">", constant = 2 })
    s("set_output_side", true); s("output_left_condition", { first_signal = V("signal-3"), comparator = "=", constant = 3 })
    s("output_right_condition", { first_signal = V("signal-4"), comparator = "≠", constant = 4 })
    s("set_filter", true)
  elseif t == "train-stop" then
    s("send_to_train", false); s("read_from_train", true); s("read_stopped_train", true); s("stopped_train_signal", V("signal-1"))
    s("set_trains_limit", true); s("trains_limit_signal", V("signal-2")); s("read_trains_count", true)
    s("trains_count_signal", V("signal-3")); s("set_priority", true); s("priority_signal", V("signal-4"))
  elseif t == "rail-signal" or t == "rail-chain-signal" then
    s("close_signal", true); s("circuit_condition", COND); s("read_signal", true)
    s("red_signal", V("signal-1")); s("orange_signal", V("signal-2")); s("green_signal", V("signal-3")); s("blue_signal", V("signal-4"))
  elseif t == "roboport" then
    s("read_items_mode", defines.control_behavior.roboport.read_items_mode.missing_requests); s("read_robot_stats", true)
    s("available_logistic_output_signal", V("signal-1")); s("total_logistic_output_signal", V("signal-2"))
    s("available_construction_output_signal", V("signal-3")); s("total_construction_output_signal", V("signal-4"))
    s("roboport_count_output_signal", V("signal-5"))
  elseif t == "rocket-silo" then
    s("read_mode", defines.control_behavior.rocket_silo.read_mode.orbital_requests); s("read_launched", true); s("launched_signal", V("signal-1"))
  elseif t == "accumulator" then
    s("read_charge", false); s("output_signal", V("signal-1"))
  elseif t == "boiler" then
    s("read_fuel", true)
  elseif t == "reactor" then
    s("read_fuel", true); s("read_temperature", true); s("temperature_signal", V("signal-1"))
  elseif t == "heat-pipe" then
    s("read_temperature", true); s("temperature_signal", V("signal-1"))
  elseif t == "pipe" or t == "pipe-to-ground" or t == "storage-tank" then
    s("circuit_exclusive_mode_of_operation", defines.control_behavior.single_fluid_box.exclusive_mode.send_segment_contents)
    s("read_temperature", true); s("temperature_signal", V("signal-1"))
  elseif t == "pump" then
    s("set_filter", true)
  elseif t == "mining-drill" then
    s("circuit_read_resources", false); s("resource_read_mode", defines.control_behavior.mining_drill.resource_read_mode.entire_patch)
  elseif t == "artillery-turret" then
    s("read_ammo", false)
  elseif t == "wall" then
    s("open_gate", true); s("circuit_condition", COND); s("read_sensor", true); s("output_signal", V("signal-1"))
  elseif t == "lab" then
    s("read_contents", false); s("read_research_cost", true); s("read_technology_level", true); s("technology_level_signal", V("signal-1"))
  elseif t == "radar" then
    s("mode", defines.control_behavior.radar.mode.universe)
  elseif t == "agricultural-tower" then
    s("read_contents", true); s("enable_harvesting_condition", true); s("harvesting_condition", COND)
    s("enable_planting_condition", true); s("planting_condition", { first_signal = V("signal-P"), comparator = "<", constant = 9 })
  elseif t == "ammo-turret" or t == "electric-turret" then
    s("read_ammo", true); s("set_priority_list", true); s("set_ignore_unlisted_targets", true)
    s("ignore_unlisted_targets_condition", COND)
  elseif t == "asteroid-collector" then
    s("set_filter", true); s("read_content", true); s("include_hands", false)
  end
end

-- name, extra create_entity fields; a building that needs something under it is noted if it can't be made.
local CASES = {
  { "steel-furnace" }, { "electric-furnace" }, { "recycler" }, { "splitter" }, { "train-stop" },
  { "rail-signal" }, { "rail-chain-signal" }, { "power-switch" }, { "accumulator" }, { "boiler" }, { "heat-exchanger" },
  { "nuclear-reactor" }, { "heating-tower" }, { "heat-pipe" }, { "pipe" }, { "pipe-to-ground" }, { "storage-tank" },
  { "pump" }, { "offshore-pump" }, { "electric-mining-drill" }, { "burner-mining-drill" }, { "artillery-turret" },
  { "land-mine" }, { "roboport" }, { "stone-wall" }, { "lab" }, { "radar" }, { "agricultural-tower" },
  { "gun-turret" }, { "laser-turret" }, { "asteroid-collector" }, { "rocket-silo" },
}

local function prepare(s)
  s.request_to_generate_chunks({ 0, 0 }, 14)
  s.force_generate_chunk_requests()
  local box = { { -20, -20 }, { 400, 40 } }
  for _, e in pairs(s.find_entities(box)) do if e.valid and e.type ~= "character" then e.destroy() end end
  s.destroy_decoratives({ area = box })
  local tiles = {}
  for x = -20, 400 do for y = -20, 40 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  s.set_tiles(tiles)
end

local function build(s)
  local x = 0
  for _, case in ipairs(CASES) do
    local name = case[1]
    try("build " .. name, function()
      local e = s.create_entity({ name = name, position = { x, 0 }, force = "player", direction = defines.direction.north })
      if not e then error("could not place") end
      local cc = s.create_entity({ name = "constant-combinator", position = { x, 8 }, force = "player" })
      if name == "stone-wall" then
        -- a wall takes a wire only beside a gate
        s.create_entity({ name = "gate", position = { x + 1, 0 }, force = "player", direction = defines.direction.east })
      end
      local area = { { x - 7, -7 }, { x + 7, 9 } }
      export(name, "plain", s, area)
      local red = e.get_wire_connector(defines.wire_connector_id.circuit_red, true)
      if not red.connect_to(cc.get_wire_connector(defines.wire_connector_id.circuit_red, true), false, defines.wire_origin.player) then
        note(name .. ": the wire didn't connect")
      end
      export(name, "wired", s, area)
      local cb = e.get_or_create_control_behavior()
      if cb then set_all(e, cb) else note(name .. ": no control behavior") end
      export(name, "set", s, area)
      built[#built + 1] = { name = name, entity = e }
    end)
    x = x + 12
  end
end

-- ---- Screenshots: open each window for the player, shoot two ticks later, close ----

local shot_index, shot_phase = 1, 0

local function screenshots(player)
  local b = built[shot_index]
  if not b then return true end
  if shot_phase == 0 then
    if b.entity.valid then player.opened = b.entity end
    shot_phase = 1
  elseif shot_phase == 2 then
    if player.opened then
      game.take_screenshot({ player = player, show_gui = true, path = OUT .. b.name .. ".png", anti_alias = true })
    else
      note(b.name .. ": its window didn't open for the screenshot")
    end
  elseif shot_phase == 4 then
    player.opened = nil
    shot_index, shot_phase = shot_index + 1, -1
  end
  shot_phase = shot_phase + 1
  return false
end

script.on_event(defines.events.on_tick, function(event)
  local player = game.players[1]
  if event.tick == 30 then
    game.forces.player.research_all_technologies()
    scratch = game.create_inventory(1)
  elseif event.tick == 60 then
    local s = game.surfaces.nauvis
    try("prepare", function() prepare(s) end)
    build(s)
    helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false)
    if player then
      -- god mode: no reach to keep a window from opening, as from the map view
      try("god", function() player.set_controller({ type = defines.controllers.god }) end)
      player.teleport({ 180, 0 })
    end
  elseif event.tick > 90 then
    if not player or screenshots(player) then
      helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false)
      helpers.write_file(OUT .. "done.txt", "done\n", false)
      script.on_event(defines.events.on_tick, nil)
    end
  end
end)
