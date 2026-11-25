AggregateRooms
==============

Combine Zelda II Randomizer room definitions into one JSON or YAML file.
Extract the archive and run AggregateRooms from a terminal. On Windows,
the executable is AggregateRooms.exe.

Windows example

  .\AggregateRooms.exe --output PalaceRooms.yaml first.json second.yaml

Linux and macOS example

  chmod +x ./AggregateRooms
  ./AggregateRooms --output PalaceRooms.yaml first.json second.yaml

Run chmod after extracting the ZIP to restore executable permissions.

Pass one or more .json or .yaml input files. You can mix formats in
one command. The output extension determines the format. Output follows
the order of the input files and the rooms within each file.

Use --help to see the command syntax.
