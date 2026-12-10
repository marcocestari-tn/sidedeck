# Security

SideDeck runs a Windows service with high privileges and listens on the home network when you allow it, so
security reports are taken seriously.

## Reporting a problem

Please **do not open a public issue** for a vulnerability. Use GitHub's private reporting instead: on the
repository page, **Security → Report a vulnerability**. Say which version or commit, how to reproduce it and
what an attacker would gain.

For everything that is not a vulnerability (a bug, a question on the model below), a normal issue is fine.

## What SideDeck promises

- The editor and every control API (`/editor`, `/api/admin/*`) answer only to requests made on the PC
  itself: loopback connection, `localhost` in the address, matching origin.
- From the network, only paired devices get data; the PC stores only a fingerprint of each device's secret.
- A device can only say "this widget was touched" or send a command from a closed list. What happens is read
  on the PC from the saved layout; devices never receive paths, shortcuts or targets.
- The service never presses keys and never opens programs. Those run in the helper, with the normal rights of
  the logged-in user; the helper refuses to run elevated.

Anything that breaks one of these is a vulnerability.

## What is out of scope

- SideDeck speaks plain HTTP and is meant for a private home network. Someone already inside that network can
  read the traffic of a paired device. Do not expose port 8750 to the internet.
- Whoever sits at the PC with the user's session can open the editor: that is the design.
