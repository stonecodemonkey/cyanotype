-- Blueprint Designer step 5 probe (development use only): m4-design §9 step 5. Run as a scenario (see run.ps1).
-- Each variant (a building in one state: plain, wired, every option set, each selector mode, ...) is built on its
-- own patch, a constant combinator beside it to take a red wire where the variant is wired, set through the API,
-- exported, and then its window opened for the player and screenshotted. Writes under script-output/bpd-probe-5/:
--   results.txt  "BP <variant> <export string>", "ERR ...", "NOTE ..."
--   <variant>.png the window's screenshot
--   done.txt     written last

local OUT = "bpd-probe-5/"
local lines = {}
local scratch
local built = {}

local function note(text) lines[#lines + 1] = "NOTE " .. text end
local function try(label, fn)
  local ok, err = pcall(fn)
  if not ok then lines[#lines + 1] = "ERR " .. label .. " " .. tostring(err) end
  return ok
end

local function export(label, surface, area)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = area })
  local ok, text = pcall(stack.export_stack)
  lines[#lines + 1] = "BP " .. label .. " " .. (ok and text or ("failed: " .. tostring(text)))
end

local function V(name) return { type = "virtual", name = name } end
local RED = { red = true, green = false }
local GREEN = { red = false, green = true }

local function selector(op, extra)
  return function(e, cb)
    local p = { operation = op }
    for k, v in pairs(extra or {}) do p[k] = v end
    cb.parameters = p
  end
end

-- label, prototype, wired, setup(entity, control behavior)
local VARIANTS = {
  { "constant-plain", "constant-combinator", false },
  { "constant-wired", "constant-combinator", true },
  { "constant-set", "constant-combinator", true, function(e, cb)
      try("enabled", function() cb.enabled = false end)
      try("section 1", function()
        local s = cb.get_section(1) or cb.add_section()
        s.set_slot(1, { value = { type = "item", name = "iron-plate", quality = "normal" }, min = 10 })
        s.set_slot(2, { value = { type = "virtual", name = "signal-A", quality = "normal" }, min = -3 })
        s.set_slot(3, { value = { type = "fluid", name = "water", quality = "normal" }, min = 1000 })
      end)
      try("section 2", function()
        local s = cb.add_section("Probe group")
        s.multiplier = 2
        s.active = false
        s.set_slot(1, { value = { type = "item", name = "copper-plate", quality = "rare" }, min = 5 })
      end)
      try("description", function() e.combinator_description = "Probe note" end)
    end },
  { "arithmetic-plain", "arithmetic-combinator", false },
  { "arithmetic-wired", "arithmetic-combinator", true },
  { "arithmetic-set", "arithmetic-combinator", true, function(e, cb)
      cb.parameters = { first_signal = V("signal-A"), first_signal_networks = RED, operation = "+", second_constant = 5, output_signal = V("signal-B") }
      try("description", function() e.combinator_description = "Probe note" end)
    end },
  { "arithmetic-each", "arithmetic-combinator", true, function(e, cb)
      cb.parameters = { first_signal = V("signal-each"), operation = "%", second_signal = V("signal-B"), second_signal_networks = GREEN, output_signal = V("signal-each") }
    end },
  { "arithmetic-constant-first", "arithmetic-combinator", true, function(e, cb)
      cb.parameters = { first_constant = 7, operation = "<<", second_signal = V("signal-C"), output_signal = V("signal-D") }
    end },
  { "decider-plain", "decider-combinator", false },
  { "decider-wired", "decider-combinator", true },
  { "decider-set", "decider-combinator", true, function(e, cb)
      cb.parameters = {
        conditions = {
          { first_signal = V("signal-A"), first_signal_networks = RED, comparator = ">", constant = 5 },
          { compare_type = "or", first_signal = V("signal-B"), comparator = "≤", second_signal = V("signal-C"), second_signal_networks = GREEN },
          { compare_type = "and", first_signal = V("signal-anything"), comparator = "≠", constant = 0 },
        },
        outputs = {
          { signal = V("signal-C"), copy_count_from_input = false, constant = 3 },
          { signal = V("signal-D"), copy_count_from_input = true, networks = GREEN },
        },
        else_outputs = { { signal = V("signal-E"), copy_count_from_input = false } },
      }
      try("description", function() e.combinator_description = "Probe note" end)
    end },
  { "selector-plain", "selector-combinator", false },
  { "selector-wired", "selector-combinator", true },
  { "selector-select", "selector-combinator", true, selector("select", { select_max = false, index_signal = V("signal-I"), index_comparator = ">" }) },
  { "selector-select-constant", "selector-combinator", true, selector("select", { select_max = true, index_constant = 3 }) },
  { "selector-count", "selector-combinator", true, selector("count", { count_signal = V("signal-C") }) },
  { "selector-random", "selector-combinator", true, selector("random", { random_update_interval = 60 }) },
  { "selector-stack-size", "selector-combinator", true, selector("stack-size") },
  { "selector-rocket-capacity", "selector-combinator", true, selector("rocket-capacity") },
  { "selector-quality-filter", "selector-combinator", true, selector("quality-filter", { quality_filter = { quality = "rare", comparator = ">" } }) },
  { "selector-quality-transfer-static", "selector-combinator", true, selector("quality-transfer", { select_quality_from_signal = false, quality_source_static = "epic", quality_destination_signal = V("signal-Q") }) },
  { "selector-quality-transfer-signal", "selector-combinator", true, selector("quality-transfer", { select_quality_from_signal = true, quality_source_signal = V("signal-S"), quality_destination_signal = V("signal-Q") }) },
  { "selector-quality-select", "selector-combinator", true, selector("quality-select", { select_highest_quality = false }) },
  { "selector-time", "selector-combinator", true, selector("time", { game_tick_signal = V("signal-T"), day_tick_signal = V("signal-D"), day_length_signal = V("signal-L") }) },
  { "speaker-plain", "programmable-speaker", false },
  { "speaker-wired", "programmable-speaker", true },
  { "speaker-set", "programmable-speaker", true, function(e, cb)
      try("parameters", function() e.parameters = { playback_volume = 0.5, playback_mode = "surface", allow_polyphony = true, volume_controlled_by_signal = true, volume_signal_id = V("signal-V") } end)
      try("alert", function() e.alert_parameters = { show_alert = true, show_on_map = false, icon_signal_id = V("signal-A"), alert_message = "Probe alert" } end)
      try("circuit_parameters", function() cb.circuit_parameters = { signal_value_is_pitch = true, instrument_id = 2, note_id = 3, stop_playing_sounds = true } end)
      try("circuit_condition", function() cb.circuit_condition = { first_signal = V("signal-A"), comparator = ">", constant = 5 } end)
    end },
  { "speaker-global", "programmable-speaker", true, function(e, cb)
      try("parameters", function() e.parameters = { playback_volume = 1, playback_mode = "global", allow_polyphony = false, volume_controlled_by_signal = false } end)
    end },
  { "display-plain", "display-panel", false },
  { "display-plain-set", "display-panel", false, function(e, cb)
      try("text", function() e.display_panel_text = "Probe text" end)
      try("icon", function() e.display_panel_icon = V("signal-A") end)
      try("always_show", function() e.display_panel_always_show = true end)
      try("show_in_chart", function() e.display_panel_show_in_chart = true end)
    end },
  { "display-wired", "display-panel", true },
  { "display-wired-set", "display-panel", true, function(e, cb)
      local records = {
        { icon = V("signal-A"), text = "First", condition = { first_signal = V("signal-A"), comparator = ">", constant = 0 } },
        { icon = { type = "item", name = "iron-plate" }, text = "Second", condition = { first_signal = V("signal-B"), comparator = "=", second_signal = V("signal-C") } },
      }
      for i, r in ipairs(records) do
        if not try("add_record " .. i, function() cb.add_record(i, r) end) then
          try("set_record " .. i, function() cb.set_record(i, r) end)
        end
      end
      note("display records_count " .. tostring(cb.records_count) .. " max " .. tostring(cb.max_records_count))
      try("always_show", function() e.display_panel_always_show = true end)
    end },
}

local function prepare(s)
  s.request_to_generate_chunks({ 0, 0 }, 14)
  s.force_generate_chunk_requests()
  local box = { { -20, -20 }, { 420, 40 } }
  for _, e in pairs(s.find_entities(box)) do if e.valid and e.type ~= "character" then e.destroy() end end
  s.destroy_decoratives({ area = box })
  local tiles = {}
  for x = -20, 420 do for y = -20, 40 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  s.set_tiles(tiles)
end

local function build(s)
  local x = 0
  for _, v in ipairs(VARIANTS) do
    local label, name, wired, setup = v[1], v[2], v[3], v[4]
    try("build " .. label, function()
      local e = s.create_entity({ name = name, position = { x, 0 }, force = "player", direction = defines.direction.north })
      if not e then error("could not place") end
      if wired then
        local cc = s.create_entity({ name = "constant-combinator", position = { x, 6 }, force = "player" })
        local id = defines.wire_connector_id.circuit_red
        if name == "arithmetic-combinator" or name == "decider-combinator" or name == "selector-combinator" then
          id = defines.wire_connector_id.combinator_input_red
        end
        local red = e.get_wire_connector(id, true)
        if not red.connect_to(cc.get_wire_connector(defines.wire_connector_id.circuit_red, true), false, defines.wire_origin.player) then
          note(label .. ": the wire didn't connect")
        end
      end
      if setup then
        local cb = e.get_or_create_control_behavior()
        try("setup " .. label, function() setup(e, cb) end)
      end
      export(label, s, { { x - 3, -3 }, { x + 3, 3 } })
      built[#built + 1] = { name = label, entity = e }
    end)
    x = x + 12
  end
end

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
      try("god", function() player.set_controller({ type = defines.controllers.god }) end)
      player.teleport({ 200, 0 })
    end
  elseif event.tick > 90 then
    if not player or screenshots(player) then
      helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false)
      helpers.write_file(OUT .. "done.txt", "done\n", false)
      script.on_event(defines.events.on_tick, nil)
    end
  end
end)
