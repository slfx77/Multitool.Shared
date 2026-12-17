# Inter-session coordination

The relay is its own project at `C:/dev/Multitool/Relay`, outside this repository. Its rules and commands are in
`C:/dev/Multitool/Relay/README.md`.

In short: a message goes to the inbox of the one agent that must act on it, as one `.md` file; nothing is broadcast and
no status is posted. Builds queue in `tools/scripts/build.ps1` (three machine-wide slots, 4 GiB of commit headroom).
Desktop windows and commits in a shared tree use the relay's named locks.

`tools/scripts/inter_session.py` and `INTER-SESSION.md` served the earlier single-log relay and are no longer used.
