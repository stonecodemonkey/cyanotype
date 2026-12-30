-- Cyanotype, dev only: what the game draws for a pipe's network (docs/pipe-network.md). Unattended: each case wipes the
-- map, lays its buildings out, and puts one under the cursor by script. Then a shoot-*.txt has run.ps1 picture the
-- game's window. Only documented API (doc-html/runtime-api.json) is used.
local OUT = "bpd-pipe-network/"
local lines = {}
local player, surface
local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end

local function make(name, x, y, direction, recipe, ghost)
  local t = { name = name, position = { x, y }, direction = direction or 0, force = "player" }
  if ghost then t.inner_name = name; t.name = "entity-ghost" end
  local e = surface.create_entity(t)
  if not e then log("ERR no " .. name .. " at " .. x .. "," .. y); return nil end
  if recipe then e.set_recipe(recipe) end
  return e
end
local function pipes(x1, y1, x2, y2, ghost)
  local last
  for x = math.min(x1, x2), math.max(x1, x2) do for y = math.min(y1, y2), math.max(y1, y2) do
    last = make("pipe", x + 0.5, y + 0.5, 0, nil, ghost)
  end end
  return last
end
local function fill(e, fluid, amount) if e then e.set_fluid(1, { name = fluid, amount = amount or 60 }) end end

-- A line with a corner, a tee, a cross, a dead end, a tank and a pair of pipes to ground.
local function shapes(fluid, ghost)
  local target = pipes(-8, 0, -4, 0, ghost)
  pipes(-8, 1, -8, 4, ghost)
  pipes(-6, -3, -6, -1, ghost)
  pipes(-4, -2, -4, -1, ghost)
  pipes(-4, 1, -4, 2, ghost)
  make("pipe-to-ground", -2.5, 0.5, 12, nil, ghost)
  make("pipe-to-ground", 3.5, 0.5, 4, nil, ghost)
  pipes(4, 0, 6, 0, ghost)
  make("storage-tank", 7.5, 2.5, 0, nil, ghost)
  if fluid then fill(target, fluid, 200) end
  return target
end

-- Pipes to each connection of a machine, three tiles out, each line with its box's fluid.
local around
local function served(name, recipe, fluids, x, y)
  return around(make(name, x or 0.5, y or 0.5, 0, recipe), fluids)
end
around = function(m, fluids)
  local n = 0
  for i = 1, m.fluids_count do
    for _, p in pairs(m.get_fluid_box_pipe_connections(i)) do
      n = n + 1
      local dx, dy = p.target_position.x - p.position.x, p.target_position.y - p.position.y
      local first
      for k = 0, 2 do
        local e = make("pipe", p.target_position.x + dx * k, p.target_position.y + dy * k)
        first = first or e
      end
      if fluids and fluids[i] then fill(first, fluids[i]) end
    end
  end
  return m
end

-- An overextended line (docs/pipeline-extent.md) with a pair of pipes to ground, a boiler, a tank and a chemical plant on it.
local function long()
  pipes(-170, 0, -13, 0)
  make("pipe-to-ground", -11.5, 0.5, 12); make("pipe-to-ground", -6.5, 0.5, 4)
  pipes(-6, 0, -2, 0); make("boiler", 0.5, 0, 0); pipes(2, 0, 170, 0)
  make("storage-tank", 7.5, 2.5, 0); make("chemical-plant", 13.5, 2.5, 0, "sulfuric-acid")
end
local function long_at(x, y)
  return function() long(); return surface.find_entities_filtered({ position = { x, y } })[1] end
end

local CASES = {
  { name = "01-shapes-not-hovered", lay = function() shapes("water") end },
  { name = "02-shapes-empty", lay = function() return shapes() end },
  { name = "03-shapes-water", lay = function() return shapes("water") end },
  { name = "04-shapes-heavy-oil", lay = function() return shapes("heavy-oil") end },
  { name = "05-shapes-ghosts", lay = function() return shapes(nil, true) end },
  { name = "06-refinery", lay = function() return served("oil-refinery", "advanced-oil-processing", { "water", "crude-oil", "heavy-oil", "light-oil", "petroleum-gas" }) end },
  { name = "07-refinery-empty", lay = function() return served("oil-refinery", "advanced-oil-processing") end },
  { name = "08-em-plant-passes", lay = function() return served("electromagnetic-plant", "supercapacitor", { "electrolyte" }, 0, 0) end },
  { name = "09-em-plant-two-fluids", lay = function() return served("electromagnetic-plant", "electromagnetic-science-pack", { "electrolyte", "holmium-solution" }, 0, 0) end },
  { name = "10-em-plant-pipe-hovered", lay = function()
      served("electromagnetic-plant", "supercapacitor", { "electrolyte" }, 0, 0)
      return surface.find_entities_filtered({ name = "pipe" })[1]
    end },
  { name = "11-two-fluids-meet", lay = function()
      pipes(-6, 0, -3, 0); pipes(2, -1, 5, -1)
      fill(surface.find_entity("pipe", { -2.5, 0.5 }), "holmium-solution")
      fill(surface.find_entity("pipe", { 2.5, -0.5 }), "electrolyte")
      make("electromagnetic-plant", 0, 0, 0, "supercapacitor")
      return surface.find_entity("pipe", { -2.5, 0.5 })
    end },
  { name = "12-chemical-plant-one-fluid", lay = function() return served("chemical-plant", "sulfuric-acid", { "water", "sulfuric-acid" }) end },
  { name = "13-pump", lay = function()
      pipes(-0, -5, 0, -2); pipes(0, 1, 0, 4)
      fill(surface.find_entity("pipe", { 0.5, 1.5 }), "water")
      return make("pump", 0.5, 0, 0)
    end },
  { name = "14-boiler", lay = function() return served("boiler", nil, { "water", "steam" }, 0.5, 0) end },
  { name = "15-thruster", lay = function() return served("thruster", nil, { "thruster-fuel", "thruster-oxidizer" }, 0, 0.5) end },
  { name = "16-shapes-zoomed-out", zoom = 0.4, lay = function() return shapes("water") end },
  { name = "17-shapes-far-out", zoom = 0.2, lay = function() return shapes("water") end },
  { name = "18-overextended", zoom = 1, lay = function()
      pipes(-170, 0, 170, 0); return surface.find_entity("pipe", { 0.5, 0.5 })
    end },
  { name = "19-overextended-not-hovered", zoom = 1, lay = function() pipes(-170, 0, 170, 0) end },
  { name = "20-overextended-not-hovered-no-alt", zoom = 1, plain = true, lay = function() pipes(-170, 0, 170, 0) end },
  { name = "21-shapes-water-no-alt", plain = true, lay = function() return shapes("water") end },
  -- The rest answers the review of the spec: what a pipe's network shows where fluid doesn't pass through, and flips.
  { name = "22-refinery-input-pipe", lay = function()
      local m = served("oil-refinery", "advanced-oil-processing", { "water", "crude-oil", "heavy-oil", "light-oil", "petroleum-gas" })
      return surface.find_entity("pipe", { -0.5, 4.5 })
    end },
  { name = "23-refinery-output-pipe", lay = function()
      served("oil-refinery", "advanced-oil-processing", { "water", "crude-oil", "heavy-oil", "light-oil", "petroleum-gas" })
      return surface.find_entity("pipe", { 0.5, -3.5 })
    end },
  { name = "24-plants-face-to-face", plain = true, lay = function()
      make("chemical-plant", -5.5, -1.5, 8, "sulfuric-acid"); make("chemical-plant", -5.5, 1.5, 0, "sulfuric-acid") -- inputs
      make("chemical-plant", 0.5, -1.5, 0, "sulfuric-acid"); make("chemical-plant", 0.5, 1.5, 8, "sulfuric-acid") -- outputs
      make("chemical-plant", 6.5, -1.5, 0, "sulfuric-acid"); make("chemical-plant", 6.5, 1.5, 0, "sulfuric-acid") -- output to input
    end },
  { name = "25-steam", lay = function() return shapes("steam") end },
  { name = "26-lithium-brine", lay = function() return shapes("lithium-brine") end },
  { name = "27-crude-oil", lay = function() return shapes("crude-oil") end },
  { name = "28-em-plant-alone", lay = function() return make("electromagnetic-plant", 0, 0, 0, "supercapacitor") end },
  { name = "29-valve-plain-side", lay = function()
      pipes(0, 1, 0, 4); pipes(0, -4, 0, -1); make("one-way-valve", 0.5, 0.5, 0)
      fill(surface.find_entity("pipe", { 0.5, 2.5 }), "water")
      return surface.find_entity("pipe", { 0.5, 3.5 })
    end },
  { name = "30-valve-output-side", lay = function()
      pipes(0, 1, 0, 4); pipes(0, -4, 0, -1); make("one-way-valve", 0.5, 0.5, 0)
      fill(surface.find_entity("pipe", { 0.5, 2.5 }), "water")
      return surface.find_entity("pipe", { 0.5, -2.5 })
    end },
  { name = "31-fusion", lay = function()
      local r = make("fusion-reactor", 0, 2, 0); make("fusion-generator", -1.5, -3.5, 0); return r
    end },
  { name = "32-em-plant-two-fluids-meet-hovered", lay = function()
      pipes(-6, 0, -3, 0); pipes(2, -1, 5, -1)
      fill(surface.find_entity("pipe", { -2.5, 0.5 }), "holmium-solution")
      fill(surface.find_entity("pipe", { 2.5, -0.5 }), "electrolyte")
      return make("electromagnetic-plant", 0, 0, 0, "supercapacitor")
    end },
  { name = "33-em-plant-flipped-h", lay = function()
      local m = make("electromagnetic-plant", 0, 0, 0, "electromagnetic-science-pack"); m.flip({ horizontal = true })
      return around(m, { "electrolyte", "holmium-solution" })
    end },
  { name = "34-em-plant-flipped-v", lay = function()
      local m = make("electromagnetic-plant", 0, 0, 0, "electromagnetic-science-pack"); m.flip({ horizontal = false })
      return around(m, { "electrolyte", "holmium-solution" })
    end },
  { name = "35-pumpjacks", lay = function()
      for i, how in ipairs({ "", "h", "v" }) do
        make("crude-oil", i * 6 - 11.5, 0.5)
        local m = make("pumpjack", i * 6 - 11.5, 0.5, 0)
        if m and how ~= "" then m.flip({ horizontal = how == "h" }) end
        if m then around(m, {}) end
      end
    end },
  { name = "36-steam-engines-in-a-row", lay = function()
      make("steam-engine", 0.5, 2.5, 0); local e = make("steam-engine", 0.5, -2.5, 0); pipes(0, 5, 0, 5)
      fill(surface.find_entity("pipe", { 0.5, 5.5 }), "steam"); return e
    end },
  { name = "37-em-plants-side-by-side", lay = function()
      make("electromagnetic-plant", 0, 0, 0, "supercapacitor"); local m = make("electromagnetic-plant", 4, 0, 0, "supercapacitor")
      m.mirroring = true; pipes(-6, 0, -3, 0); fill(surface.find_entity("pipe", { -2.5, 0.5 }), "electrolyte")
      return surface.find_entity("pipe", { -4.5, 0.5 })
    end },
  { name = "38-boiler-one-side-open", lay = function()
      pipes(-5, 0, -2, 0); fill(surface.find_entity("pipe", { -2.5, 0.5 }), "water")
      return make("boiler", 0.5, 0, 0)
    end },
  { name = "39-boiler-one-side-open-pipe", lay = function()
      pipes(-5, 0, -2, 0); fill(surface.find_entity("pipe", { -2.5, 0.5 }), "water"); make("boiler", 0.5, 0, 0)
      return surface.find_entity("pipe", { -3.5, 0.5 })
    end },
  { name = "40-fusion-joined", lay = function()
      local r = make("fusion-reactor", 0, 3, 0); make("fusion-generator", -0.5, -2.5, 0)
      r.set_fluid(2, { name = "fusion-plasma", amount = 5, temperature = 1000000 }); return r
    end },
  { name = "41-under-a-wire", lay = function()
      local a, b = make("medium-electric-pole", -4.5, 2.5), make("medium-electric-pole", 3.5, 2.5)
      for _, w in ipairs({ defines.wire_connector_id.circuit_red, defines.wire_connector_id.circuit_green }) do
        a.get_wire_connector(w, true).connect_to(b.get_wire_connector(w, true))
      end
      pipes(-5, 0, 4, 0); pipes(-3, -3, -3, 3); pipes(0, -3, 0, 3); fill(surface.find_entity("pipe", { 0.5, 0.5 }), "water", 200)
      return surface.find_entity("pipe", { 0.5, 0.5 })
    end },
  -- How long a pipeline may be, and what an overextended one looks like (docs/pipeline-extent.md §7).
  { name = "42-row-of-320", zoom = 1, lay = function() pipes(-160, 0, 159, 0); return surface.find_entity("pipe", { 0.5, 0.5 }) end },
  { name = "43-row-of-321", zoom = 1, lay = function() pipes(-160, 0, 160, 0); return surface.find_entity("pipe", { 0.5, 0.5 }) end },
  { name = "44-upright-321", zoom = 1, lay = function() pipes(0, -160, 0, 160); return surface.find_entity("pipe", { 0.5, 0.5 }) end },
  { name = "45-l-of-200", zoom = 1, lay = function()
      pipes(-100, 0, 99, 0); pipes(-100, 1, -100, 199); return surface.find_entity("pipe", { 0.5, 0.5 })
    end },
  { name = "46-long-not-hovered", zoom = 1.5, lay = function() long() end },
  { name = "47-long-not-hovered-no-alt", zoom = 1.5, plain = true, lay = function() long() end },
  { name = "48-long-pipe-hovered", zoom = 1.5, lay = long_at(3.5, 0.5) },
  { name = "49-long-pipe-to-ground-hovered", zoom = 1.5, lay = long_at(-6.5, 0.5) },
  { name = "50-long-tank-hovered", zoom = 1.5, lay = long_at(7.5, 2.5) },
  { name = "51-long-plant-hovered", zoom = 1.5, lay = long_at(13.5, 2.5) },
  { name = "52-long-boiler-hovered", zoom = 1.5, lay = long_at(0.5, 0) },
  { name = "53-long-zoomed-out", zoom = 0.4, lay = function() long() end },
  { name = "54-long-far-out", zoom = 0.15, lay = function() long() end },
  { name = "55-long-end", zoom = 1.5, at = { 165, 0.5 }, lay = function() long() end },
  { name = "56-thruster-extent", lay = function() return served("thruster", nil, nil, 0, 0.5) end },
  { name = "57-fusion-reactor-extent", lay = function() return served("fusion-reactor", nil, nil, 0, 0) end },
}

-- Every pipeline laid out, with the extent the game gives it.
local function extents()
  local seen = {}
  for _, e in pairs(surface.find_entities()) do
    for i = 1, e.fluids_count or 0 do
      if e.has_fluid_segment(i) then
        local id = e.get_fluid_segment_id(i)
        if not seen[id] then
          seen[id] = true
          local b = e.get_fluid_segment_extent_bounding_box(i)
          log(string.format("  EXTENT %s: %g by %g, from %g,%g to %g,%g", e.name, b.right_bottom.x - b.left_top.x, b.right_bottom.y - b.left_top.y,
            b.left_top.x, b.left_top.y, b.right_bottom.x, b.right_bottom.y))
        end
      end
    end
  end
end
local function status(e)
  for name, value in pairs(defines.entity_status) do if value == e.status then return name end end
end

local FROM = 1 -- run.ps1 -From N puts N here, to picture only the cases from the Nth on
for _ = 2, FROM do table.remove(CASES, 1) end

local function world()
  player = game.players[1]
  surface = game.create_surface("bpd-pipes", { width = 512, height = 512, default_enable_all_autoplace_controls = false })
  surface.generate_with_lab_tiles = true
  surface.request_to_generate_chunks({ 0, 0 }, 8)
  surface.force_generate_chunk_requests()
  surface.always_day, surface.peaceful_mode = true, true
  for _, e in pairs(surface.find_entities()) do if e.valid and e.type ~= "character" then e.destroy() end end
  game.forces.player.research_all_technologies()
  local character = player.character
  player.set_controller({ type = defines.controllers.god }) -- nobody standing in the picture
  if character then character.destroy() end
  player.teleport({ 0.5, 0.5 }, surface)
  player.game_view_settings.update_entity_selection = false
end

local function lay(case)
  player.selected = nil
  for _, e in pairs(surface.find_entities()) do if e.valid and e.type ~= "character" then e.destroy() end end
  player.zoom = case.zoom or 2
  player.teleport(case.at or { 0.5, 0.5 }, surface)
  player.game_view_settings.show_entity_info = not case.plain -- alt mode
  return case.lay()
end

local STEP = 90 -- ticks a case
local target
script.on_event(defines.events.on_tick, function(e)
  local ok, err = pcall(function()
    if e.tick == 30 then world() end
    local t = e.tick - 120
    if t < 0 then return end
    local i, phase = math.floor(t / STEP) + 1, t % STEP
    local case = CASES[i]
    if not case then
      if t == #CASES * STEP then helpers.write_file(OUT .. "done.txt", "done", false) end
      return
    end
    if phase == 0 then target = nil; target = lay(case) end
    if target and target.valid then player.selected = target end
    if phase == 45 then
      local s = player.selected
      log("SHOT " .. case.name .. " selected=" .. (s and s.name .. " status=" .. tostring(status(s)) or "none"))
      if case.zoom or case.name:find("extent") then extents() end
      helpers.write_file(OUT .. "shoot-" .. i .. ".txt", case.name, false)
    end
  end)
  if not ok then log("ERR " .. e.tick .. " " .. tostring(err)) end
end)
