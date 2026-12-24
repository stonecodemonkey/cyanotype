# M4 done check

**Passed, 2026-12-23. M4 is done.** M4 is done when a wired circuit setup made in the designer works in the game (proposal, M4 row; m4-plan step 11).

## 1. What was run

Draft 1 of this page planned a new vanilla build: an assembler line kept at 10 to 50 gears by a decider combinator. The user pointed out that the step tests had already covered each piece of it, so the check was made smaller, on their call. They took the Ratio check blueprint (mod-support §8 step 6) and added a requester chest in the designer, wired red to the Ratio combinator.

The string exported from the designer, decoded with `blueprint.py` before it was pasted:
- **Ratio combinator:** its program (`show "Iron" red_in[#iron-plate]`) in `tags`, kept as written in Fields.
- **Requester chest:** one logistic section asking for 100 iron plate at normal quality, `import_from: nauvis`, as the game writes a request.
- **Wire:** red, from the chest (connector 1) to the combinator's red input (connector 1).
- **First-wire defaults:** the chest's `control_behavior` got `empty_slots_signal` signal-E and `circuit_condition_enabled: false`, as the game writes them (step 3a export run).

In a fresh save, the user pasted and built it. The chest asked for its iron, and the Ratio combinator showed the chest's iron count over the red wire. Everything worked.

## 2. What the step tests covered

These parts of M4 did not go into the game in this run. Each was matched to the game's own exports or screenshots while its step was built, and tested by the user:
- **Recipes, modules and quality:** steps 2 and 3, against 421 `set_recipe` and `can_insert` answers.
- **Combinators and machines' circuit conditions:** steps 4 and 5, from the export runs `m4-probe-4a`, `-4b` and `-5`.
- **Copy and paste of settings:** 6a, from the paste matrix.
- **Copper wire by hand:** 6b.
- **Sagging wires:** 6c.
- **Alt mode:** step 1.

A combinator's output can be wired to its own input. The wire tool refuses only a wire that starts and ends on the same connector (`MainWindow.Wiring.cs`).
