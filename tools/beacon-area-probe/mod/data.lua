-- Prototypes the game doesn't have, to tell apart rules its own buildings can't (docs/beacon-area.md §3).
local function copy(kind, from, name, set)
  local p = table.deepcopy(data.raw[kind][from])
  p.name = name
  p.next_upgrade, p.fast_replaceable_group = nil, nil
  for k, v in pairs(set) do p[k] = v end
  data:extend({ p })
end
local small, wide = { { -0.7, -0.7 }, { 0.7, 0.7 } }, { { -1.5, -1.5 }, { 1.5, 1.5 } }
-- Allows only what no beacon sends; sends nothing at all; a collision box much smaller than its selection box.
copy("assembling-machine", "assembling-machine-2", "bpd-productivity-only", { allowed_effects = { "productivity" } })
copy("assembling-machine", "assembling-machine-2", "bpd-no-slots", { module_slots = 0 })
copy("assembling-machine", "assembling-machine-2", "bpd-small-box", { collision_box = small, selection_box = wide, fluid_boxes = {} })
copy("beacon", "beacon", "bpd-small-beacon", { collision_box = small, selection_box = wide })
copy("beacon", "beacon", "bpd-quality-beacon", { quality_affects_supply_area_distance = true })
