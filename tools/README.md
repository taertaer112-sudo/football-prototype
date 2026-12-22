# tools

Helpers that run outside Unity, against the pure C# match core.

## sim-harness

Compiles `Assets/Scripts/Match/{Core,Ai,Sim}` with the dotnet SDK and runs it without a Unity licence.

```sh
cd tools/sim-harness
dotnet run -- --calib 1000 20 /tmp/calib.csv   # 20 matches from seed 1000, one CSV line per match
python3 ../calib-aggregate.py /tmp/calib.csv   # averages
```

`--calib` writes one line per match, so a batch can be split across several commands and aggregated
afterwards. Every number the AI is tuned against comes from this.

## position-map

```sh
dotnet run -- --map 31337 /tmp/posmap.csv      # records positions once a second for a full match
python3 ../position-map.py /tmp/posmap.csv /tmp/position-map.png
```

The recorder writes player positions (side, role, shirt, x, z) plus every shot and goal. The script
draws trails, average positions per player, and a per-team occupation heat map with shots and goals.
