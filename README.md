# ComandoColor

Version 0.4.0 — Among Us IL2CPP / BepInEx 6.

## Commands

- `/color <color>`, `/colour <color>`, `/cor <cor>`: set your own color.
- `/color list` / `/cor lista`: list available colors.
- `/color <player> <color>`: the host changes the selected player's color.
- `/accept`: the host accepts the latest pending request from a non-host player.

Non-host color changes are sent to the host through a dedicated ComandoColor RPC. The host sees the requester, target, and requested color in chat. Each new request replaces the previous pending request.

Normal chat messages pass through to Among Us unchanged. ComandoColor no longer forces the chat button visible.
