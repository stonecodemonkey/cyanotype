-- Blueprint Designer step 4b confirm run (development use only): m4-design §9 step 4. Run as a scenario (see run.ps1).
-- Sets, through the API, the four fields the 4b windows write from the API reference alone, and exports each
-- building: the lab's research conditions, the radar's channel, the asteroid collector's chunk filters, the silo's
-- automatic requests; and a turret's target list, already known from the user's library, to compare.
-- Writes script-output/bpd-probe-4b/results.txt ("BP <name> <stage> <string>", "ERR ...", "NOTE ...") and done.txt.

local OUT = "bpd-probe-4b/"
local lines = {}
local scratch

local function note(text) lines[#lines + 1] = "NOTE " .. text end
local function try(label, fn)
  local ok, err = pcall(fn)
  if not ok then lines[#lines + 1] = "ERR " .. label .. " " .. tostring(err) end
  return ok
end

local function export(name, stage, surface, area)
  local stack = scratch[1]
  stack.set_stack({ name = "blueprint" })
  stack.create_blueprint({ surface = surface, force = "player", area = area })
  local ok, text = pcall(stack.export_stack)
  lines[#lines + 1] = "BP " .. name .. " " .. stage .. " " .. (ok and text or ("failed: " .. tostring(text)))
end

local function V(name) return { type = "virtual", name = name } end

local CASES = {
  { "lab", function(e, cb)
      try("set_research", function() cb.set_research = true end)
      try("research_conditions", function()
        cb.research_conditions = {
          { condition = { first_signal = { type = "item", name = "automation-science-pack" }, comparator = ">", constant = 10000 }, name = "mining-productivity-3", count = 8 },
          { name = "automation" },
          { condition = { first_signal = V("signal-A"), comparator = "<", constant = 1 } },
        }
      end)
    end },
  { "radar", function(e, cb)
      try("mode", function() cb.mode = defines.control_behavior.radar.mode.universe end)
      try("universe_channel", function() cb.universe_channel = V("signal-1") end)
    end },
  { "asteroid-collector", function(e, cb)
      note("asteroid-collector filter_slot_count " .. tostring(e.filter_slot_count))
      try("set_filter 1", function() e.set_filter(1, "metallic-asteroid-chunk") end)
      try("set_filter 3", function() e.set_filter(3, "oxide-asteroid-chunk") end)
    end },
  { "rocket-silo", function(e, cb)
      try("use_transitional_requests", function() e.use_transitional_requests = true end)
    end },
  { "gun-turret", function(e, cb)
      try("priority 1", function() e.set_priority_target(1, "small-biter") end)
      try("priority 3", function() e.set_priority_target(3, "big-biter") end)
      try("ignore", function() e.ignore_unprioritised_targets = true end)
    end },
}

local function prepare(s)
  s.request_to_generate_chunks({ 0, 0 }, 8)
  s.force_generate_chunk_requests()
  local box = { { -20, -20 }, { 120, 40 } }
  for _, e in pairs(s.find_entities(box)) do if e.valid and e.type ~= "character" then e.destroy() end end
  s.destroy_decoratives({ area = box })
  local tiles = {}
  for x = -20, 120 do for y = -20, 40 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  s.set_tiles(tiles)
end

local function build(s)
  local x = 0
  for _, case in ipairs(CASES) do
    local name, set = case[1], case[2]
    try("build " .. name, function()
      local e = s.create_entity({ name = name, position = { x, 0 }, force = "player" })
      if not e then error("could not place") end
      local cc = s.create_entity({ name = "constant-combinator", position = { x, 8 }, force = "player" })
      local area = { { x - 7, -7 }, { x + 7, 9 } }
      local red = e.get_wire_connector(defines.wire_connector_id.circuit_red, true)
      if red then red.connect_to(cc.get_wire_connector(defines.wire_connector_id.circuit_red, true), false, defines.wire_origin.player) end
      export(name, "wired", s, area)
      set(e, e.get_or_create_control_behavior())
      export(name, "set", s, area)
    end)
    x = x + 14
  end
end

script.on_event(defines.events.on_tick, function(event)
  if event.tick == 30 then
    game.forces.player.research_all_technologies()
    scratch = game.create_inventory(1)
  elseif event.tick == 60 then
    local s = game.surfaces.nauvis
    try("prepare", function() prepare(s) end)
    build(s)
    helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false)
    helpers.write_file(OUT .. "done.txt", "done\n", false)
    script.on_event(defines.events.on_tick, nil)
  end
end)
