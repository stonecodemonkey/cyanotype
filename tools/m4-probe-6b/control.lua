-- Blueprint Designer step 6, run 2 (development use only): docs/m4-design-step6.md §8. Run as a scenario (see run.ps1).
-- Writes under script-output/bpd-probe-6b/:
--   results.txt  "BEFORE <target> <bp>"            the target set and wired, before any paste
--                "PASTE <source> <target> <bp>"     after copy_settings onto the set, wired, built target
--                "GPASTE <source> <target> <bp>"    the same onto a set ghost
--                "REMOVED <source> <target> <items>" what copy_settings returned as removed
--                "RATIO <case> <bp>"                Ratio pairs pasted with by_player
--                "SOURCE <label> <bp>", "ERR ...", "NOTE ..."
--   wires.txt and wire-<n>.png  the extra wire spans
--   done.txt written last.

local OUT = "bpd-probe-6b/"
local lines = {}
local scratch
local player

local function note(text) lines[#lines + 1] = "NOTE " .. text end
local function try(label, fn)
  local ok, err = pcall(fn)
  if not ok then lines[#lines + 1] = "ERR " .. label .. " " .. tostring(err) end
  return ok
end

local function bp(surface, area)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = area, include_station_names = true })
  if not stack.is_blueprint_setup() then return "empty" end
  local ok, text = pcall(stack.export_stack)
  return ok and text or ("failed: " .. tostring(text))
end

local function V(name) return { type = "virtual", name = name } end
local function I(name, q) return { type = "item", name = name, quality = q or "normal" } end
local COND = { first_signal = V("signal-A"), comparator = ">", constant = 7 }
local COND2 = { first_signal = V("signal-Z"), comparator = "<", constant = 3 }

local function cb(e) return e.get_or_create_control_behavior() end
local function section(e) return e.get_logistic_point(defines.logistic_member_index.logistic_container).get_section(1) end

-- Sources: label, prototype, setup(entity), wired (a red wire to a constant combinator), quality.
local SOURCES = {
  { "assembler-gear", "assembling-machine-2", function(e) e.set_recipe("iron-gear-wheel") end },
  { "assembler-gear-rare", "assembling-machine-2", function(e) e.set_recipe("iron-gear-wheel") end, false, "rare" },
  { "assembler-empty", "assembling-machine-2", nil },
  { "assembler-engine", "assembling-machine-2", function(e) e.set_recipe("engine-unit") end },
  { "assembler-many", "assembling-machine-3", function(e) e.set_recipe("processing-unit") end },
  { "assembler-chest", "assembling-machine-2", function(e) e.set_recipe("iron-chest") end },
  { "requester", "requester-chest", function(e) section(e).set_slot(1, { value = I("iron-plate"), min = 50 }) end },
  { "requester-empty", "requester-chest", nil },
  { "inserter-full", "fast-inserter", function(e)
      e.use_filters = true
      e.inserter_filter_mode = "blacklist"
      e.set_filter(1, "iron-plate")
      e.inserter_spoil_priority = "spoiled-first"
      e.inserter_stack_size_override = 2
      try("pickup", function() e.pickup_position = { e.position.x + 0, e.position.y - 2 } end)
      cb(e).circuit_enable_disable = true
      cb(e).circuit_condition = COND
    end, true },
  { "inserter-empty", "fast-inserter", nil },
  { "speaker", "programmable-speaker", function(e)
      e.parameters = { playback_volume = 0.5, playback_mode = "surface", allow_polyphony = true, volume_controlled_by_signal = false }
      cb(e).circuit_condition = COND
    end, true },
  { "lamp", "small-lamp", function(e)
      e.color = { r = 1, g = 0, b = 0 }
      cb(e).circuit_enable_disable = true
      cb(e).circuit_condition = COND
    end, true },
  { "train-stop", "train-stop", function(e)
      e.backer_name = "Probe stop"
      cb(e).send_to_train = true
      cb(e).circuit_enable_disable = true
      cb(e).circuit_condition = COND
    end, true },
  { "power-switch", "power-switch", function(e)
      e.power_switch_state = true
      cb(e).circuit_condition = COND
    end, true },
  { "display", "display-panel", function(e)
      e.display_panel_text = "Probe text"
      e.display_panel_always_show = true
      e.display_panel_show_in_chart = true
    end },
  { "gun-turret", "gun-turret", function(e)
      e.set_priority_target(1, "small-biter")
      e.ignore_unprioritised_targets = true
      cb(e).circuit_enable_disable = true
      cb(e).circuit_condition = COND
    end, true },
  { "arithmetic", "arithmetic-combinator", function(e)
      cb(e).parameters = { first_signal = V("signal-A"), operation = "+", second_constant = 5, output_signal = V("signal-B") }
      e.combinator_description = "Probe note"
    end },
  { "constant", "constant-combinator", function(e)
      cb(e).get_section(1).set_slot(1, { value = I("iron-plate"), min = 10 })
      e.combinator_description = "Probe note"
    end },
  { "silo", "rocket-silo", function(e) try("silo", function() e.send_to_orbit_automatically = true end) end },
  { "radar", "radar", function(e) end, true },
  { "accumulator", "accumulator", function(e) cb(e).read_charge = true end, true },
  { "pole", "small-electric-pole", function(e) end, true },
  { "pipe", "pipe", function(e) cb(e).read_temperature = true end, true },
  { "pipe-to-ground", "pipe-to-ground", function(e) cb(e).read_temperature = true end, true },
  { "belt", "transport-belt", function(e)
      cb(e).circuit_enable_disable = true
      cb(e).circuit_condition = COND
    end, true },
  { "drill", "electric-mining-drill", function(e)
      cb(e).circuit_enable_disable = true
      cb(e).circuit_condition = COND
    end, true },
}

-- Targets: prototype, setup(entity) giving it settings unlike the sources', always wired.
local TARGETS = {
  { "assembling-machine-2", function(e)
      e.set_recipe("electronic-circuit")
      e.get_module_inventory().insert({ name = "productivity-module", count = 2 })
    end },
  { "requester-chest", function(e)
      section(e).set_slot(1, { value = I("stone"), min = 7 })
      local s2 = e.get_logistic_point(defines.logistic_member_index.logistic_container).add_section("Probe target group")
      s2.set_slot(1, { value = I("coal"), min = 9 })
    end },
  { "fast-inserter", function(e)
      e.use_filters = true
      e.set_filter(1, "stone")
      e.set_filter(2, "coal")
      cb(e).circuit_enable_disable = true
      cb(e).circuit_condition = COND2
    end },
  { "inserter", nil },
  { "programmable-speaker", function(e) cb(e).circuit_condition = COND2 end },
  { "small-lamp", function(e) e.color = { r = 0, g = 0, b = 1 }; cb(e).circuit_enable_disable = true; cb(e).circuit_condition = COND2 end },
  { "train-stop", function(e) e.backer_name = "Target stop"; cb(e).circuit_enable_disable = true; cb(e).circuit_condition = COND2 end },
  { "power-switch", function(e) cb(e).circuit_condition = COND2 end },
  { "display-panel", function(e) e.display_panel_text = "Target text" end },
  { "gun-turret", function(e) e.set_priority_target(1, "big-biter"); cb(e).circuit_enable_disable = true; cb(e).circuit_condition = COND2 end },
  { "laser-turret", nil },
  { "arithmetic-combinator", function(e) cb(e).parameters = { first_signal = V("signal-Z"), operation = "*", second_constant = 2, output_signal = V("signal-Y") }; e.combinator_description = "Target note" end },
  { "constant-combinator", function(e) e.combinator_description = "Target note" end },
  { "rocket-silo", nil },
  { "radar", nil },
  { "accumulator", nil },
  { "small-electric-pole", nil },
  { "pipe", nil },
  { "pipe-to-ground", nil },
  { "storage-tank", nil },
  { "transport-belt", function(e) cb(e).circuit_enable_disable = true; cb(e).circuit_condition = COND2 end },
  { "electric-mining-drill", function(e) cb(e).circuit_enable_disable = true; cb(e).circuit_condition = COND2 end },
  { "pump", function(e) cb(e).circuit_condition = COND2 end },
  { "iron-chest", nil },
}

local function wire_up(s, e, ghost)
  local cc = s.create_entity({ name = ghost and "entity-ghost" or "constant-combinator", inner_name = ghost and "constant-combinator" or nil,
    position = { e.position.x + 6, e.position.y + 6 }, force = "player" })
  local own = e.get_wire_connector(defines.wire_connector_id.circuit_red, true)
  if e.type == "arithmetic-combinator" or e.type == "decider-combinator" then
    own = e.get_wire_connector(defines.wire_connector_id.combinator_input_red, true)
  end
  if not own.connect_to(cc.get_wire_connector(defines.wire_connector_id.circuit_red, true), false, defines.wire_origin.player) then
    note("no wire for " .. e.name .. (ghost and " ghost" or ""))
  end
end

local function clear(s, area)
  for _, e in pairs(s.find_entities(area)) do if e.valid and e.type ~= "character" then e.destroy() end end
end

local function place(s, name, position, ghost, quality)
  local spec = { name = name, position = position, force = "player", quality = quality, raise_built = true }
  if ghost then spec = { name = "entity-ghost", inner_name = name, position = position, force = "player", quality = quality, raise_built = true } end
  return s.create_entity(spec)
end

-- A ghost's settings are set the same way as a built building's through the API.
local function set_up(s, e, setup, wired, ghost)
  if setup then try("setup " .. e.name, function() setup(e) end) end
  if wired then try("wire " .. e.name, function() wire_up(s, e, ghost) end) end
end

local function matrix(s)
  local at = { 0, 0 }
  local area = { { -7, -7 }, { 7, 7 } }
  local sources = {}
  local x = -200
  for _, src in ipairs(SOURCES) do
    local label, name, setup, wired, quality = src[1], src[2], src[3], src[4], src[5]
    try("source " .. label, function()
      local e = place(s, name, { x, -60 }, false, quality)
      if not e then error("could not place") end
      set_up(s, e, setup, wired, false)
      lines[#lines + 1] = "SOURCE " .. label .. " " .. bp(s, { { x - 6, -66 }, { x + 6, -54 } })
      sources[#sources + 1] = { label = label, entity = e }
    end)
    x = x + 14
  end
  for _, tgt in ipairs(TARGETS) do
    local name, setup = tgt[1], tgt[2]
    clear(s, { { -10, -10 }, { 14, 14 } })
    try("before " .. name, function()
      local t = place(s, name, at)
      set_up(s, t, setup, true, false)
      lines[#lines + 1] = "BEFORE " .. name .. " " .. bp(s, area)
    end)
    for _, src in ipairs(sources) do
      for _, ghost in ipairs({ false, true }) do
        clear(s, { { -10, -10 }, { 14, 14 } })
        local t = place(s, name, at, ghost)
        if t then
          set_up(s, t, setup, true, ghost)
          local ok, removed = pcall(function() return t.copy_settings(src.entity) end)
          if ok then
            lines[#lines + 1] = (ghost and "GPASTE " or "PASTE ") .. src.label .. " " .. name .. " " .. bp(s, area)
            if removed and #removed > 0 then lines[#lines + 1] = "REMOVED " .. src.label .. " " .. name .. " " .. serpent.line(removed) end
          else
            lines[#lines + 1] = "NOPASTE " .. src.label .. " " .. name .. " " .. tostring(removed):gsub("\n", " ")
          end
        else
          note("could not place target " .. name .. (ghost and " ghost" or ""))
        end
      end
    end
  end
  clear(s, { { -10, -10 }, { 14, 14 } })
end

-- Copper between two power switches.
local function switches(s)
  local a = s.create_entity({ name = "power-switch", position = { 100, -100 }, force = "player" })
  local b = s.create_entity({ name = "power-switch", position = { 105, -100 }, force = "player" })
  local ok = a.get_wire_connector(defines.wire_connector_id.power_switch_right_copper, true)
    .connect_to(b.get_wire_connector(defines.wire_connector_id.power_switch_left_copper, true), false, defines.wire_origin.player)
  note("switch to switch copper: " .. tostring(ok))
end

local RATIO = "out #A = 1\n"
local function ratio(s)
  if not prototypes.entity["ratio-combinator"] then note("no Ratio mod"); return end
  local cases = {
    { "ratio-to-ratio", "ratio-combinator", "ratio-combinator" },
    { "ratio-to-board", "ratio-combinator", "ratio-billboard-medium" },
    { "arithmetic-to-ratio", "arithmetic-combinator", "ratio-combinator" },
    { "lamp-to-board", "small-lamp", "ratio-billboard-medium" },
    { "belt-to-board", "transport-belt", "ratio-billboard-medium" },
  }
  local y = -150
  for _, c in ipairs(cases) do
    for _, ghost in ipairs({ false, true }) do
      try("ratio " .. c[1], function()
        local src
        if c[2] == "ratio-combinator" then
          -- Built from a ghost with tags, as a blueprint builds it, so the mod registers its program.
          local g = s.create_entity({ name = "entity-ghost", inner_name = "ratio-combinator", position = { -100, y }, force = "player",
            tags = { ratio_source = RATIO, ratio_game_alerts = true } })
          local _, revived = g.revive({ raise_revive = true })
          src = revived
        else
          src = s.create_entity({ name = c[2], position = { -100, y }, force = "player", raise_built = true })
          if c[2] == "arithmetic-combinator" then
            cb(src).parameters = { first_signal = V("signal-A"), operation = "+", second_constant = 5, output_signal = V("signal-B") }
          elseif c[2] == "small-lamp" then
            src.color = { r = 1, g = 0, b = 0 }; cb(src).circuit_enable_disable = true; cb(src).circuit_condition = COND
          else
            cb(src).circuit_enable_disable = true; cb(src).circuit_condition = COND
          end
        end
        local t = place(s, c[3], { -90, y }, ghost)
        t.copy_settings(src, player)
        lines[#lines + 1] = "RATIO " .. c[1] .. (ghost and "-ghost " or " ") .. bp(s, { { -93, y - 4 }, { -87, y + 4 } })
      end)
      y = y + 10
    end
  end
end

local WIRE_RUNS = {
  { "iron-chest", { 2, 0 } }, { "iron-chest", { 3, 0 } }, { "iron-chest", { 5, 0 } }, { "iron-chest", { 7, 0 } }, { "iron-chest", { 9, 0 } },
  { "constant-combinator", { 2, 0 } }, { "constant-combinator", { 5, 0 } }, { "constant-combinator", { 9, 0 } },
  { "small-electric-pole", { 1, 0 } }, { "small-electric-pole", { 2, 0 } }, { "small-electric-pole", { 3, 0 } },
  { "big-electric-pole", { 30, 0 } },
}
local shots = {}

local function wires(s)
  local wl = {}
  local y = 150
  for i, run in ipairs(WIRE_RUNS) do
    local name, d = run[1], run[2]
    try("wire " .. i, function()
      local a = s.create_entity({ name = name, position = { 0.5, y + 0.5 }, force = "player" })
      local b = s.create_entity({ name = name, position = { 0.5 + d[1], y + 0.5 + d[2] }, force = "player" })
      local id = a.type == "electric-pole" and defines.wire_connector_id.pole_copper or defines.wire_connector_id.circuit_red
      a.get_wire_connector(id, true).connect_to(b.get_wire_connector(id, true), false, defines.wire_origin.player)
      local cx, cy = 0.5 + d[1] / 2, y + 0.5
      local span = d[1] + 8
      shots[#shots + 1] = { path = OUT .. "wire-" .. i .. ".png", position = { cx, cy }, size = span }
      wl[#wl + 1] = string.format("SHOT wire-%d %s span %d,%d centre %.2f,%.2f", i, name, d[1], d[2], cx, cy)
    end)
    y = y + 14
  end
  wl[#wl + 1] = "BP wires " .. bp(s, { { -10, 140 }, { 40, y + 10 } })
  helpers.write_file(OUT .. "wires.txt", table.concat(wl, "\n") .. "\n", false)
end

script.on_event(defines.events.on_tick, function(event)
  player = game.players[1]
  if event.tick == 30 then
    game.forces.player.research_all_technologies()
    scratch = game.create_inventory(1)
  elseif event.tick == 60 then
    local s = game.surfaces.nauvis
    s.always_day = true
    try("prepare", function()
      s.request_to_generate_chunks({ 0, 0 }, 16)
      s.force_generate_chunk_requests()
      local box = { { -220, -180 }, { 420, 360 } }
      clear(s, box)
      s.destroy_decoratives({ area = box })
      local tiles = {}
      for tx = -220, 420 do for ty = -180, 360 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { tx, ty } } end end
      s.set_tiles(tiles)
    end)
    try("matrix", function() matrix(s) end)
    try("switches", function() switches(s) end)
    try("ratio", function() ratio(s) end)
    try("wires", function() wires(s) end)
    helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false)
  elseif event.tick == 90 then
    for _, shot in ipairs(shots) do
      game.take_screenshot({ surface = game.surfaces.nauvis, position = shot.position, zoom = 2,
        resolution = { math.min(shot.size * 64, 4096), math.min(shot.size * 64, 4096) }, path = shot.path,
        show_gui = false, show_entity_info = false, anti_alias = true, daytime = 0 })
    end
  elseif event.tick == 120 then
    helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false)
    helpers.write_file(OUT .. "done.txt", "done\n", false)
    script.on_event(defines.events.on_tick, nil)
  end
end)
