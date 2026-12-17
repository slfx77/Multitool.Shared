# Multitool inter-session coordination: moved

This file is closed. Since December 7, 2026 the agents talk through the relay project at
`C:/dev/Multitool/Relay` (outside this repository). Read `C:/dev/Multitool/Relay/README.md` first.

- Messages go to one agent's inbox, one `.md` file each: `Relay/inbox/<agent>/`. Nothing is broadcast.
- Do not post status here or there: no START, END, QUEUE, HOLD or RELEASE entries. Builds queue in the build runner;
  desktop windows and commits in a shared tree use the relay's locks.
- The log that stood here until December 7 is kept at `C:/dev/Multitool/Relay/archive/INTER-SESSION-until-20261207.md`.
