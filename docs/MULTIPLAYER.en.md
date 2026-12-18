# Space Fleet RTS multiplayer

[Download for Windows x64](https://github.com/frogorata/space-fleet-rts/releases/latest/download/SpaceFleetRTS-Windows-x64.zip) · [Русский](MULTIPLAYER.md) · [Back to the game](../README.md)

Check the version number in the main menu. Everyone, including a dedicated server, needs the same version. Each player can choose English or Russian independently.

## Pause and speed

Press **Space** to propose pausing or resuming, or **− / +** to propose a speed change. The proposer votes yes automatically. Everyone else has 20 seconds to respond below the timer. Bots do not vote. If anyone declines, disconnects or misses the vote, play stays at the current setting.

During a shared pause you can give orders and choose the speed for resuming. **Esc** opens your own menu while online play continues.

## Join a friend

1. Open **Play → Multiplayer → Join by code**.
2. For your first match, paste the **entire invitation**, including the address, port and code after `#`. Click **Join**.
3. The game remembers the address after a successful connection. Next time the host can use **Code only** and send eight characters. Ask for the full invitation again if the host or tunnel changes.

Guests only need the game. No Playit or GitHub account is required to join.

## Host via Playit

Only the host needs this setup to play over the internet through Playit.

1. Install the [Windows agent](https://playit.gg/download/windows) and link it to your account. Keep the claim link and keys private.
2. Create a **UDP** tunnel for one port. Choose **Global**, set the local address to `127.0.0.1` and local port to `24731`. Leave **Proxy Protocol** off.
3. Copy the **public domain and external port** from the Playit dashboard in the form `domain:port`. The external port may differ from 24731.
4. In the game, choose **Play → Multiplayer → Host via Playit**. Paste the domain and external port without `https://` and click **Create room**. The game starts the server. Keep both the game and agent running.
5. Click **Copy for internet** and share the invitation privately. You can disable the tunnel after the match.

## Local network

Select **Create room**, then **LAN only** or **Copy for LAN**. Guests paste the invitation into **Join by code**. Addresses starting with `192.168.` normally work only on the same local network. The regular room option also attempts automatic port forwarding via UPnP.

## Teams and starting positions

The letter identifies your team, the number your slot. Players have separate bases, fleets and alloy reserves. Allies share vision and capture score.

| Match | Human slots | AI slots |
| --- | --- | --- |
| Duel | A1, B1 | — |
| Co-op | A1, A2 | B1, B2 |
| Free for all | A1, B1, C1 | — |

The host chooses a map and mode. Leave an **Open slot** for each friend and choose a difficulty for each bot. Once all human slots are filled, click **Start match**.

## Troubleshooting

- **No response** — check the version, tunnel status and external port. Resend the full invitation. Keep `Start-Server.cmd` closed when hosting from the game menu.
- **Connection lost** — keep the game open. The client tries to reconnect for up to two minutes. Leaving for the main menu discards the reconnect key.
- **Invitation shared by mistake** — click **New code**. The previous invitation expires. Connected players remain in the room.
- **Separate server process** — on the host PC, run `Start-Server.cmd` and choose **Create on dedicated server** with `127.0.0.1:24731`. Guests use **Join by code → Server settings** to set the public Playit address and external port, then enter the code. Each process hosts one room. Closing it ends the match.
