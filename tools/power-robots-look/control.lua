-- Cyanotype, dev only: what the game shows with the cursor over a pole, a powered building or a roboport, and its rules
-- for who powers whom and which roboports join (docs/power-and-robots.md section 5). Unattended, as
-- tools/turret-range-look: first the rules are asked of the game and written to results.txt, then each case is laid out
-- with a building under the cursor by script, and a shoot-*.txt has run.ps1 picture the window.
-- Only documented API (doc-html/runtime-api.json) is used.
local OUT = "bpd-power-robots/"
local ONLY = ""
local AREA = { { -130, -130 }, { 130, 130 } }
local lines = {}
local N, E = defines.direction.north, defines.direction.east
local player, surface
local function log(t) lines[#lines + 1] = t; helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false) end

local function make(name, x, y, quality, direction)
  local e = surface.create_entity({ name = name, position = { x, y }, direction = direction, quality = quality, force = "player", raise_built = false })
  if not e then log("ERR no " .. name .. " at " .. x .. "," .. y) end
  return e
end

local function wipe()
  player.clear_cursor()
  player.get_main_inventory().clear()
  player.selected = nil
  for _, e in pairs(surface.find_entities_filtered({ area = AREA })) do
    if e.valid and e.type ~= "character" then e.destroy() end
  end
end

-- ---- The rules ----
-- Each placement is laid out in one tick and read in the next: the docs don't say when networks and cells are worked out.

local checks, answers = {}, {}

-- A building at each half tile from a pole, along x, along y and along the diagonal: powered, or not.
local function power_checks(pole, quality, building, from, to, direction)
  for _, way in ipairs({ "x", "y", "diagonal" }) do
    for d = from, to, 0.5 do
      checks[#checks + 1] = {
        lay = function()
          local p = make(pole, 0, 0, quality)
          local e = surface.create_entity({ name = building, direction = direction, force = "player",
            position = { p.position.x + (way ~= "y" and d or 0), p.position.y + (way ~= "x" and d or 0) } })
          return p, e
        end,
        read = function(p, e)
          if not (e and e.valid) then return end
          local n = 0
          for _ in pairs(e.electric_networks or {}) do n = n + 1 end
          local b = e.bounding_box
          answers[#answers + 1] = { kind = "power", pole = pole, quality = quality, reach = prototypes.entity[pole].get_supply_area_distance(quality),
            building = building, direction = direction or 0, way = way, powered = n > 0,
            left = b.left_top.x - p.position.x, top = b.left_top.y - p.position.y,
            right = b.right_bottom.x - p.position.x, bottom = b.right_bottom.y - p.position.y, turned = b.orientation or 0 }
        end,
      }
    end
  end
end

local function charge(e) e.energy = e.electric_buffer_size end

local function robot_check(dx, dy, quality)
  checks[#checks + 1] = {
    lay = function()
      local a, b = make("roboport", 0, 0, quality), make("roboport", dx, dy, quality)
      charge(a); charge(b)
      return a, b
    end,
    read = function(a, b)
      local c, o = a.logistic_cell, b.logistic_cell
      answers[#answers + 1] = { kind = "robots", quality = quality or "normal", dx = b.position.x - a.position.x, dy = b.position.y - a.position.y,
        joined = c.is_neighbour_with(o), neighbours = #c.neighbours, transmitting = c.transmitting,
        logistic = c.logistic_radius, construction = c.construction_radius, connection = c.logistics_connection_distance }
    end,
  }
end

local function plan_checks()
  power_checks("small-electric-pole", "normal", "inserter", 1, 5)
  power_checks("medium-electric-pole", "normal", "inserter", 1, 6)
  power_checks("big-electric-pole", "normal", "inserter", 1.5, 5)
  power_checks("big-electric-pole", "normal", "assembling-machine-2", 2.5, 6)
  power_checks("medium-electric-pole", "normal", "assembling-machine-2", 2, 7)
  power_checks("substation", "normal", "assembling-machine-2", 8, 13)
  power_checks("medium-electric-pole", "legendary", "inserter", 7, 11)
  for _, way in ipairs({ N, E }) do
    power_checks("medium-electric-pole", "normal", "steam-engine", 3, 8, way)
    power_checks("medium-electric-pole", "normal", "recycler", 3, 7, way)
  end
  for d = 46, 54 do robot_check(d, 0); robot_check(d, d); robot_check(0, d) end
  robot_check(49, 0, "legendary"); robot_check(51, 0, "legendary")
end

local function write_answers()
  helpers.write_file(OUT .. "rules.json", helpers.table_to_json(answers), false)
  local yes, no = 0, 0
  for _, a in ipairs(answers) do if a.powered or a.joined then yes = yes + 1 else no = no + 1 end end
  log("RULES " .. #answers .. " answers of " .. #checks .. ": " .. yes .. " yes, " .. no .. " no")
end

-- ---- The pictures ----

local function field(pole, quality)
  local p = make(pole, 0, 0, quality)
  make("assembling-machine-2", 3.5, 0.5); make("inserter", 0.5, -2.5); make("solar-panel", -3.5, 0.5); make("small-lamp", 1.5, 0.5);
  make("small-lamp", 2.5, 2.5); make("stone-furnace", -2, 4); make("burner-inserter", -1.5, -2.5); make("assembling-machine-2", 16.5, 0.5)
  return p
end

local CASES = {
  { name = "pole-small", zoom = 2, lay = function() return field("small-electric-pole") end },
  { name = "pole-medium", zoom = 2, lay = function() return field("medium-electric-pole") end },
  { name = "pole-medium-legendary", zoom = 1.5, lay = function() return field("medium-electric-pole", "legendary") end },
  { name = "pole-big", zoom = 2, lay = function() return field("big-electric-pole") end },
  { name = "pole-substation", zoom = 1.2, lay = function() return field("substation") end },
  { name = "pole-wired", zoom = 1.5, lay = function()
      local p = make("medium-electric-pole", 0.5, 0.5); make("medium-electric-pole", 7.5, 0.5); make("medium-electric-pole", 4.5, 6.5)
      make("medium-electric-pole", 14.5, 0.5); make("assembling-machine-2", 3.5, 3.5); return p end },
  { name = "machine-one-pole", zoom = 2, lay = function() make("medium-electric-pole", 0.5, 0.5); make("medium-electric-pole", 8.5, 0.5); return make("assembling-machine-2", 3.5, 0.5) end },
  { name = "machine-two-poles", zoom = 2, lay = function() make("medium-electric-pole", 0.5, 0.5); make("medium-electric-pole", 6.5, 0.5); return make("assembling-machine-2", 3.5, 0.5) end },
  { name = "machine-two-networks", zoom = 2, lay = function()
      local a, b = make("medium-electric-pole", 0.5, 0.5), make("medium-electric-pole", 6.5, 0.5)
      for _, p in ipairs({ a, b }) do p.get_wire_connector(defines.wire_connector_id.pole_copper, true).disconnect_all() end
      return make("assembling-machine-2", 3.5, 0.5) end },
  { name = "machine-no-pole", zoom = 2, lay = function() make("medium-electric-pole", 9.5, 0.5); return make("assembling-machine-2", 0.5, 0.5) end },
  { name = "machine-substation", zoom = 1.2, lay = function() make("substation", 0, 0); return make("assembling-machine-2", 6.5, 0.5) end },
  { name = "inserter-pole", zoom = 2, lay = function() make("medium-electric-pole", 0.5, 0.5); return make("inserter", 2.5, 0.5) end },
  { name = "solar-pole", zoom = 2, lay = function() make("medium-electric-pole", 0.5, 0.5); return make("solar-panel", 3.5, 0.5) end },
  { name = "accumulator-pole", zoom = 2, lay = function() make("medium-electric-pole", 0.5, 0.5); return make("accumulator", 3, 1) end },
  { name = "beacon-pole", zoom = 1.5, lay = function() make("medium-electric-pole", 0.5, 0.5); make("assembling-machine-2", 6.5, 0.5); return make("beacon", 3.5, 0.5) end },
  { name = "turret-pole", zoom = 1, lay = function() make("medium-electric-pole", 0.5, 0.5); return make("laser-turret", 3, 1) end },
  { name = "furnace-burner", zoom = 2, lay = function() make("medium-electric-pole", 0.5, 0.5); return make("stone-furnace", 3, 1) end },
  { name = "roboport-alone", zoom = 0.3, at = { 20.5, 0.5 }, lay = function() for _, d in ipairs({ 25, 55 }) do make("stone-wall", d + 0.5, 0.5); make("stone-wall", 0.5, d + 0.5) end return make("roboport", 0, 0) end },
  { name = "roboport-near", zoom = 1, lay = function() make("medium-electric-pole", 3.5, 0.5); make("passive-provider-chest", 6.5, 5.5); return make("roboport", 0, 0) end },
  { name = "roboport-linked", zoom = 0.3, at = { 20.5, 0.5 }, lay = function()
      local r = make("roboport", 0, 0); make("roboport", 40, 0); make("roboport", -30, 30); make("roboport", 80, 0); make("roboport", 0, -52); return r end },
  { name = "roboport-links-close", zoom = 1, at = { 12, 2 }, lay = function() local r = make("roboport", 0, 0); make("roboport", 20, 0); make("roboport", 12, 10); return r end },
  { name = "chest-in-network", zoom = 0.5, lay = function() make("roboport", -10, 0); return make("passive-provider-chest", 0.5, 0.5) end },
  { name = "hand-roboport", zoom = 0.3, at = { 20.5, 0.5 }, hand = "roboport", lay = function() make("roboport", -40, 0); make("roboport", 45, 20) end },
  { name = "hand-requester-chest", zoom = 0.3, at = { 20.5, 0.5 }, hand = "requester-chest", lay = function() make("roboport", -40, 0) end },
  { name = "hand-assembler", zoom = 1.5, hand = "assembling-machine-2", lay = function() make("medium-electric-pole", 0.5, 0.5); make("medium-electric-pole", 8.5, 0.5) end },
}
if ONLY ~= "" then
  local some = {}
  for _, c in ipairs(CASES) do if c.name:sub(1, #ONLY) == ONLY then some[#some + 1] = c end end
  CASES = some
end

local function world()
  player, surface = game.players[1], game.surfaces.nauvis
  surface.request_to_generate_chunks({ 0, 0 }, 5)
  surface.force_generate_chunk_requests()
  surface.always_day, surface.peaceful_mode = true, true
  for _, e in pairs(surface.find_entities(AREA)) do if e.valid and e.type ~= "character" then e.destroy() end end
  surface.destroy_decoratives({ area = AREA })
  local tiles = {}
  for x = -130, 129 do for y = -130, 129 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  surface.set_tiles(tiles)
  if not player.character then player.create_character() end
  player.teleport({ 20.5, 60.5 }, surface)
  player.character_build_distance_bonus, player.character_reach_distance_bonus = 400, 400
  player.game_view_settings.update_entity_selection = false
  player.game_view_settings.show_entity_info = false
end

local STEP = 100 -- ticks a case
local target, one, two
script.on_event(defines.events.on_tick, function(e)
  local ok, err = pcall(function()
    if e.tick == 30 then world() end
    if e.tick == 40 then plan_checks() end
    local r = e.tick - 60
    if r >= 0 and r < 2 * #checks then
      local c = checks[math.floor(r / 2) + 1]
      if r % 2 == 0 then
        wipe()
        one, two = c.lay()
      elseif one and one.valid then
        local fine, why = pcall(c.read, one, two)
        if not fine then log("ERR check " .. math.floor(r / 2) + 1 .. " " .. tostring(why)) end
      end
      return
    end
    if r == 2 * #checks and r > 0 then write_answers() end
    local t = r - 2 * #checks - 10
    if t < 0 then return end
    local i, phase = math.floor(t / STEP) + 1, t % STEP
    local case = CASES[i]
    if not case then
      if t == #CASES * STEP then helpers.write_file(OUT .. "done.txt", "done", false) end
      return
    end
    if phase == 0 then
      wipe()
      player.teleport(case.at or { 10.5, 2.5 }, surface)
      player.zoom = case.zoom
      target = case.lay()
      for _, port in pairs(surface.find_entities_filtered({ name = "roboport", area = AREA })) do charge(port) end
      if case.hand then player.cursor_stack.set_stack({ name = case.hand, count = 10 }) end
    end
    if target and target.valid then player.selected = target end
    if phase == 45 then
      local s = player.selected
      log("SHOT " .. case.name .. " selected=" .. (s and s.name or "none") .. " zoom=" .. player.zoom .. " hand=" .. (player.cursor_stack.valid_for_read and player.cursor_stack.name or "none"))
      helpers.write_file(OUT .. "shoot-" .. i .. ".txt", case.name, false)
    end
  end)
  if not ok then log("ERR " .. e.tick .. " " .. tostring(err)) end
end)
