# Hearth & Hold Wood-Typed Decor Fix

A small **server-only** Vintage Story mod that fixes scroll racks, bookshelves and antler mounts in
[Hearth & Hold](https://mods.vintagestory.at/hearthandhold) villages showing up as a **missing texture**
(a white block with a red `?`).

Players do not need to install anything.

## The problem

In Vintage Story 1.22, the scroll rack, bookshelf and antler mount are "wood-typed" blocks
(`BlockShapeMaterialFromAttributes`). One block code covers every wood and style; the chosen
**type** (style) and **material** (wood) live on the block entity as the attributes `type` and `material`.

Those attributes are only filled in when a **player places the block from an item stack**
(`BEBehaviorShapeMaterialFromAttributes.OnBlockPlaced` copies them from the stack).

Hearth & Hold 0.11.2 places village furniture directly with `SetBlock`
(`BlockPalette` maps `DecorKind.ScrollRack` to `scrollrack` / `bookshelf`, and the palette also uses `antlermount`).
Nothing sets `type` or `material` afterwards, so:

- the client never builds the real mesh (`Init()` needs a type and material), and the block's default shape is drawn
  with an unresolved `block/wood/debarked/{material}` texture: **white with a red `?`**;
- breaking the block drops an item with no wood or type.

Every scroll rack, bookshelf and antler mount Hearth & Hold has placed is affected.

## What this mod does

- Hooks `BEBehaviorShapeMaterialFromAttributes.Initialize` on the server (Harmony postfix).
- When a block has a missing or unknown `type` or `material`, it fills them in on the next tick:
  - type: the block's first type (`normal` for scroll racks, `1row1col` for bookshelves, `square` for antler mounts);
  - wood: `DefaultMaterial` from the config (default `oak`), or the block's first wood if that one isn't offered.
- Saves the values with the block and sends them to clients, which then render it normally.
- Blocks that already have a valid type and wood (anything a player placed) are **never changed**.
- Works on villages that already exist (when their chunks load) and on new ones.

Config: `ModConfig/HHWoodtypedDecorFix.json`

```json
{ "DefaultMaterial": "oak", "LogFirstRepairs": 25 }
```

The server log shows `[HHWoodFix] Active ...` at startup, the first repairs with their positions, and a running count.

## Suggested fix for Hearth & Hold

The proper fix belongs in Hearth & Hold: after placing a `BlockShapeMaterialFromAttributes` block, set its
attributes the same way `SetClutter` already does for clutter. For example, in `StructurePlacer`:

```csharp
// After SetBlock(...) for scrollrack / bookshelf / antlermount:
var be = api.World.BlockAccessor.GetBlockEntity(pos);
if (be?.GetBehavior<BEBehaviorShapeMaterialFromAttributes>() != null)
{
    var tree = new TreeAttribute();
    be.ToTreeAttributes(tree);
    tree.SetString("type", "normal");          // scrollrack: normal; bookshelf: 1row1col..2row2col; antlermount: square/diamond/shield
    tree.SetString("material", villageWood);    // e.g. "oak", or the culture's wood
    tree.SetFloat("meshAngleRad", angle);       // note: this behavior reads meshAngleRad, not meshAngle
    be.FromTreeAttributes(tree, api.World);
    be.MarkDirty(true);
}
```

Using the village's own wood and a fitting style per building would look better than this mod's fixed default.
Once Hearth & Hold does this, this mod has nothing left to repair and can be removed.

## Building

Requires the .NET 10 SDK and a Vintage Story 1.22 install.

```sh
dotnet build -c Release -p:VINTAGE_STORY=/path/to/vintagestory
dotnet run -c Release --project tests/Tests.csproj -p:VINTAGE_STORY=/path/to/vintagestory
```

Package `modinfo.json` and `bin/Release/net10.0/HHWoodtypedDecorFix.dll` into a zip and put it in the server's `Mods` folder.

Tested against Vintage Story 1.22.8 and Hearth & Hold 0.11.2. Built for the ProsperCraft server.

## License

MIT

**For the Vintage Story developers** — Anego Studios and the original game authors may [reuse any of our own code in the game](UPSTREAM-PERMISSION.md), including in commercial releases.
