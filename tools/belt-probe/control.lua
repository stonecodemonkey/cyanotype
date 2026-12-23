-- Blueprint Designer belt reader probe (development use only): which belts a belt reader set to
-- "Hold (all belts)" reads, so the designer can draw the game's reader rails along the same belts.
-- Run as a scenario (see run.ps1; capture.lua takes screenshots, see capture.ps1). Each case lays a few belts, puts one item of its own on each belt,
-- sets one belt to read its whole belt, and after a few ticks reads which items the wire carries.
-- Writes under script-output/bpd-belt-probe/: results.txt (one line per case), then done.txt.

local OUT = "bpd-belt-probe/"
local lines = {}
local function say(text) lines[#lines + 1] = text end

local E, S, W, N = defines.direction.east, defines.direction.south, defines.direction.west, defines.direction.north
local dirname = { [E] = "E", [S] = "S", [W] = "W", [N] = "N" }

-- Each case: belts as { name, x, y, direction, extra }, the reader's index, built at an x offset.
local cases = {
  { "straight", 3, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, E }, { "transport-belt", 2, 0, E }, { "transport-belt", 3, 0, E },
    { "transport-belt", 4, 0, E }, { "transport-belt", 5, 0, E }, { "transport-belt", 6, 0, E }, { "transport-belt", 7, 0, E } } },
  { "turn", 2, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, E }, { "transport-belt", 2, 0, E },
    { "transport-belt", 3, 0, S }, { "transport-belt", 3, 1, S }, { "transport-belt", 3, 2, W }, { "transport-belt", 2, 2, W } } },
  { "underground-before", 1, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, E },
    { "underground-belt", 2, 0, E, { type = "input" } }, { "underground-belt", 5, 0, E, { type = "output" } },
    { "transport-belt", 6, 0, E }, { "transport-belt", 7, 0, E } } },
  { "underground-after", 5, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, E },
    { "underground-belt", 2, 0, E, { type = "input" } }, { "underground-belt", 5, 0, E, { type = "output" } },
    { "transport-belt", 6, 0, E }, { "transport-belt", 7, 0, E } } },
  { "splitter-before", 1, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, E }, { "transport-belt", 2, 0, E },
    { "splitter", 3, 0.5, E }, { "transport-belt", 4, 0, E }, { "transport-belt", 5, 0, E }, { "transport-belt", 4, 1, E } } },
  { "splitter-after", 5, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, E }, { "transport-belt", 2, 0, E },
    { "splitter", 3, 0.5, E }, { "transport-belt", 4, 0, E }, { "transport-belt", 5, 0, E }, { "transport-belt", 4, 1, E } } },
  { "sideload-main", 1, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, E }, { "transport-belt", 2, 0, E }, { "transport-belt", 3, 0, E },
    { "transport-belt", 4, 0, E }, { "transport-belt", 5, 0, E },
    { "transport-belt", 3, -2, S }, { "transport-belt", 3, -1, S } } },
  { "sideload-feeder", 6, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, E }, { "transport-belt", 2, 0, E }, { "transport-belt", 3, 0, E },
    { "transport-belt", 4, 0, E }, { "transport-belt", 5, 0, E },
    { "transport-belt", 3, -2, S }, { "transport-belt", 3, -1, S } } },
  { "sideload-downstream", 5, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, E }, { "transport-belt", 2, 0, E }, { "transport-belt", 3, 0, E },
    { "transport-belt", 4, 0, E }, { "transport-belt", 5, 0, E },
    { "transport-belt", 3, -2, S }, { "transport-belt", 3, -1, S } } },
  { "two-sideloads", 0, {
    { "transport-belt", 3, 0, E }, { "transport-belt", 4, 0, E }, { "transport-belt", 5, 0, E },
    { "transport-belt", 3, -2, S }, { "transport-belt", 3, -1, S }, { "transport-belt", 3, 2, N }, { "transport-belt", 3, 1, N } } },
  { "tier-change", 1, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, E }, { "transport-belt", 2, 0, E },
    { "fast-transport-belt", 3, 0, E }, { "fast-transport-belt", 4, 0, E }, { "express-transport-belt", 5, 0, E } } },
  { "loop", 0, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, S }, { "transport-belt", 1, 1, W }, { "transport-belt", 0, 1, N } } },
  { "long-straight", 0, (function()
    local t = {}
    for x = 0, 39 do t[#t + 1] = { "transport-belt", x, 0, E } end
    return t
  end)() },
  { "two-readers", 1, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, E }, { "transport-belt", 2, 0, E }, { "transport-belt", 3, 0, E },
    { "transport-belt", 4, 0, E }, { "transport-belt", 5, 0, E } }, second_reader = 4 },
  { "lane-splitter", 1, {
    { "transport-belt", 0, 0, E }, { "transport-belt", 1, 0, E }, { "transport-belt", 2, 0, E },
    { "lane-splitter", 3, 0, E }, { "transport-belt", 4, 0, E }, { "transport-belt", 5, 0, E } } },
}

local items -- one item name per belt
local built = {}

local function prepare(s)
  s.request_to_generate_chunks({ 0, 0 }, 10)
  s.force_generate_chunk_requests()
  local box = { { -10, -40 }, { 300, 40 } }
  for _, e in pairs(s.find_entities(box)) do
    if e.valid and e.type ~= "character" then e.destroy() end
  end
  s.destroy_decoratives({ area = box })
  local tiles = {}
  for x = -10, 300 do for y = -40, 40 do tiles[#tiles + 1] = { name = "lab-dark-1", position = { x, y } } end end
  s.set_tiles(tiles)
end

local function reader(e, mode)
  local cb = e.get_or_create_control_behavior()
  cb.read_contents = true
  cb.read_contents_mode = mode
end

local function build(s)
  local next_item = 1
  local ox = 0
  for _, case in ipairs(cases) do
    local name, reader_index, belts = case[1], case[2], case[3]
    local ok, err = pcall(function()
      local entities = {}
      for i, b in ipairs(belts) do
        local spec = { name = b[1], position = { ox + b[2] + 0.5, b[3] + 0.5 }, direction = b[4], force = "player" }
        if b[1] == "splitter" then spec.position = { ox + b[2] + 0.5, b[3] + 0.5 } end
        for k, v in pairs(b[5] or {}) do spec[k] = v end
        local e = s.create_entity(spec)
        if not e then error("could not place " .. b[1] .. " #" .. i) end
        entities[i] = e
      end
      local owners = {}
      for i, e in ipairs(entities) do
        local item = items[next_item]; next_item = next_item + 1
        local line = e.get_transport_line(1)
        local put = line.insert_at_back({ name = item, count = 1 })
        owners[item] = i
        if not put then say("NOTE " .. name .. ": couldn't put " .. item .. " on #" .. i) end
      end
      local mode = defines.control_behavior.transport_belt.content_read_mode.entire_belt_hold
      local r = entities[reader_index + 1]
      reader(r, mode)
      local cc = s.create_entity({ name = "constant-combinator", position = { ox + 0.5, 6.5 }, force = "player" })
      r.get_wire_connector(defines.wire_connector_id.circuit_red, true)
        .connect_to(cc.get_wire_connector(defines.wire_connector_id.circuit_red, true), false)
      if case.second_reader then
        local r2 = entities[case.second_reader + 1]
        reader(r2, mode)
        local cc2 = s.create_entity({ name = "constant-combinator", position = { ox + 2.5, 6.5 }, force = "player" })
        r2.get_wire_connector(defines.wire_connector_id.circuit_green, true)
          .connect_to(cc2.get_wire_connector(defines.wire_connector_id.circuit_green, true), false)
      end
      built[#built + 1] = { name = name, entities = entities, owners = owners, reader = r, reader_index = reader_index + 1,
                            second = case.second_reader and entities[case.second_reader + 1], second_index = case.second_reader and case.second_reader + 1 }
    end)
    if not ok then say("ERR " .. name .. " " .. tostring(err)) end
    ox = ox + 50
  end
end

local function describe(c, i)
  local e = c.entities[i]
  return string.format("#%d %s(%g,%g %s%s)", i, e.name, e.position.x, e.position.y, dirname[e.direction] or e.direction,
    e.type == "underground-belt" and (" " .. e.belt_to_ground_type) or "")
end

local function read(c, entity, wire, index, label)
  local net = entity.get_circuit_network(wire)
  local seen = {}
  for _, sig in pairs(net and net.signals or {}) do
    local owner = c.owners[sig.signal.name]
    if owner then seen[owner] = true end
  end
  local yes, no = {}, {}
  for i = 1, #c.entities do
    if seen[i] then yes[#yes + 1] = describe(c, i) else no[#no + 1] = describe(c, i) end
  end
  local line = entity.get_transport_line(1)
  local lengths = ""
  pcall(function() lengths = string.format(" line_length=%g total_segment_length=%g", line.line_length, line.total_segment_length) end)
  say(string.format("CASE %s%s reader %s%s\n  read: %s\n  not read: %s", c.name, label, describe(c, index), lengths,
    table.concat(yes, ", "), table.concat(no, ", ")))
end

script.on_event(defines.events.on_tick, function(event)
  if event.tick == 30 then
    local s = game.surfaces.nauvis
    local ok, err = pcall(function()
      prepare(s)
      items = {}
      for name, p in pairs(prototypes.item) do
        if p.type == "item" and not p.hidden and not p.parameter and p.stack_size > 1 then items[#items + 1] = name end
      end
      table.sort(items)
      build(s)
    end)
    if not ok then say("ERR build " .. tostring(err)) end
  elseif event.tick == 33 then
    for _, c in ipairs(built) do
      pcall(read, c, c.reader, defines.wire_connector_id.circuit_red, c.reader_index, "")
      if c.second then pcall(read, c, c.second, defines.wire_connector_id.circuit_green, c.second_index, " (second reader)") end
    end
    helpers.write_file(OUT .. "results.txt", table.concat(lines, "\n") .. "\n", false)
    helpers.write_file(OUT .. "done.txt", "done\n", false)
    script.on_event(defines.events.on_tick, nil)
  end
end)
