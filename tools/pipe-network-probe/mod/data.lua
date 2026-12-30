-- A machine the game doesn't have: five fluid inputs, and recipes of one to five fluids, to see how the fluids are shared
-- out among more boxes than there are fluids (docs/pipe-network.md §2).
local p = table.deepcopy(data.raw["assembling-machine"]["cryogenic-plant"])
p.name = "bpd-five-inputs"
p.next_upgrade, p.fast_replaceable_group = nil, nil
p.crafting_categories = { "bpd-five" }
p.fluid_boxes = {}
for i = 1, 5 do
  p.fluid_boxes[i] = { production_type = "input", volume = 100, pipe_connections = { { flow_direction = "input", direction = 8, position = { i - 3, 2 } } } }
end
local fluids = { "water", "steam", "crude-oil", "heavy-oil", "light-oil" }
data:extend({ { type = "recipe-category", name = "bpd-five" }, p })
for n = 1, 5 do
  local i = {}
  for k = 1, n do i[k] = { type = "fluid", name = fluids[k], amount = 1 } end
  data:extend({ { type = "recipe", name = "bpd-fluids-" .. n, categories = { "bpd-five" }, enabled = true, ingredients = i,
    results = { { type = "item", name = "iron-plate", amount = 1 } } } })
end
-- A pipe to ground that joins only fusion plasma, to try the plasma connections with: the game has no pipe for them.
local plasma = table.deepcopy(data.raw["pipe-to-ground"]["pipe-to-ground"])
plasma.name = "bpd-plasma-plug"
for _, c in pairs(plasma.fluid_box.pipe_connections) do
  if c.connection_type ~= "underground" then c.connection_category = { "fusion-reactor", "fusion-generator" } end
end
data:extend({ plasma })
