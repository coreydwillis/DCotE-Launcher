"""The programs that come with the launcher, and what it does with them: DCoTE Recomp (the game's program), dcotemod (mod packs)
and innoextract (GOG's offline backup installer)."""
import os
import re
import shutil
import subprocess
import time
import threading
import zipfile
import zlib
from pathlib import Path
from typing import Callable, List, NamedTuple, Optional

from . import data, game, modpacks
from .i18n import t


class LauncherError(Exception):
    """Something to tell the player. The text is ready to show."""


class Cancelled(Exception):
    pass


class ModsError(Exception):
    """Mod packs that couldn't be applied: the player can play without them."""


def helpers() -> Path:
    """recomp/, dcotemod/ and innoextract are in this folder: next to the package, or platforms/linux/helpers in a checkout."""
    env = os.environ.get("DCOTE_HELPERS")
    return Path(env) if env else Path(__file__).resolve().parents[2] / "helpers"


def recomp() -> Path:
    return helpers() / "DCoTE_Recomp/bin/DCoTERecomp"


def recomp_version() -> str:
    try:
        return (helpers() / "DCoTE_Recomp/Resources/version").read_text().strip()
    except OSError:
        return ""


def dcotemod() -> Path:
    return helpers() / "dcotemod/dcotemod"


MULTIPLAYER_PORT = 39741
MULTIPLAYER_LAN_PORT = 39742   # MP_LAN_PORT in mp_net.h
MULTIPLAYER_LAN_BEACON = "DCOTELAN1"
MULTIPLAYER_PROTOCOL = 12   # MP_VERSION in DCoTE Recomp's mp_net.h
MULTIPLAYER_MODES = [
    ("coop", "Co-op"),
    ("deathmatch", "Deathmatch"),
    ("tdm", "Team Deathmatch"),
    ("elimination", "Elimination"),
    ("relic_hunt", "Relic Hunt"),
    ("relic_keeper", "Relic Keeper"),
    ("zones", "Zones"),
    ("contagion", "Contagion"),
    ("hunted", "Hunted"),
    ("tribute", "Tribute"),
    ("bloodthirst", "Bloodthirst"),
    ("raid", "Raid"),
    ("last_stand", "Last Stand (Horde)"),
    ("escape", "Escape from Innsmouth"),
]
MULTIPLAYER_MAPS = [
    ("01_HOUSE", "01 House"),
    ("02_STREETS_ONE", "02 Innsmouth Streets"),
    ("04_JAIL_BREAK", "04 Jail Break"),
    ("05_STREETS_THREE", "05 Streets Three"),
    ("06_REFINERY", "06 Refinery"),
    ("07_ESOTERIC_ORDER", "07 Esoteric Order"),
    ("08_BOAT", "08 Urania Boat"),
    ("10_AIR_FILLED_TUNNELS", "10 Air-Filled Tunnels"),
]
MULTIPLAYER_WEAPONS = [
    ("default", "Level Default"),
    ("pistols", "Pistols"),
    ("shotguns", "Shotguns"),
    ("rifles", "Rifles"),
    ("thompsons", "Tommy Guns"),
    ("melee", "Melee Only"),
    ("all", "All Weapons"),
]
SCORE_LIMIT_MODES = {"deathmatch", "tdm", "relic_hunt", "relic_keeper", "zones", "hunted", "tribute", "bloodthirst", "raid"}
FRIENDLY_FIRE_MODES = {"coop", "tdm", "relic_hunt", "zones", "raid", "last_stand", "escape"}
COOP_ENEMIES_MODES = {"coop", "last_stand", "escape"}


class LanHost(NamedTuple):
    address: str
    port: int
    version: int
    players: int
    max_players: int
    mode: str
    level: str
    host: str
    password: bool
    name: str
    last_seen: float

    def endpoint(self) -> str:
        return self.address if self.port == MULTIPLAYER_PORT else f"{self.address}:{self.port}"

    def joinable(self) -> bool:
        return (self.version == MULTIPLAYER_PROTOCOL and 1024 <= self.port <= 65535
                and not self.password and self.players < self.max_players)

    def action(self) -> str:
        if self.version != MULTIPLAYER_PROTOCOL:
            return "Other version"
        if not (1024 <= self.port <= 65535):
            return "Invalid port"
        if self.password:
            return "Password"
        if self.players >= self.max_players:
            return "Full"
        return "Join"

    def summary(self) -> str:
        labels = dict(MULTIPLAYER_MODES)
        text = f"{self.host}: {self.players}/{self.max_players} in {self.level} ({labels.get(self.mode, self.mode)})"
        if self.version != MULTIPLAYER_PROTOCOL:
            text += ", another version of the launcher"
        elif not (1024 <= self.port <= 65535):
            text += ", invalid port"
        elif self.password:
            text += ", password"
        elif self.players >= self.max_players:
            text += ", full"
        return text


def parse_host_address(text: str, default_port: int = MULTIPLAYER_PORT):
    """Parses a direct-join "host" or "host:port" target (port in 1024..65535), or returns None."""
    text = (text or "").strip()
    if not text or any(c.isspace() or c == "=" for c in text):
        return None
    if ":" in text:
        host, _, port_text = text.rpartition(":")
        if (not host or ":" in host or not port_text or len(port_text) > 5
                or not port_text.isascii() or not port_text.isdigit()):
            return None
        port = int(port_text)
        if not (1024 <= port <= 65535):
            return None
        return host, port
    return text, default_port


def parse_lan_beacon(text: str, address: str, now: Optional[float] = None) -> Optional[LanHost]:
    """Parses one DCOTELAN1 beacon line, or returns None when malformed."""
    parts = text.split("|")
    if len(parts) < 9 or len(parts) > 10 or parts[0] != MULTIPLAYER_LAN_BEACON:
        return None
    for field in parts[1:5]:
        if not field or len(field) > 5 or not field.isascii() or not field.isdigit():
            return None
    version, port, players, max_players = int(parts[1]), int(parts[2]), int(parts[3]), int(parts[4])
    if port < 1 or port > 65535 or max_players < 1 or players > max_players:
        return None
    mode, level, host, pw = parts[5], parts[6], parts[7], parts[8]
    name = parts[9] if len(parts) == 10 else ""
    if len(mode) >= 24 or len(level) >= 24 or not host or len(host) >= 24 or pw not in ("0", "1") or len(name) >= 49:
        return None
    for field in parts[5:]:
        if any(ord(c) < 32 or ord(c) == 127 for c in field):
            return None
    return LanHost(address, port, version, players, max_players, mode, level, host, pw == "1", name,
                   time.monotonic() if now is None else now)


class LanDiscovery:
    """Listens for DCOTELAN1 broadcasts on UDP port 39742 while Join is open."""

    def __init__(self):
        self._sock = None
        self._hosts = {}

    def start(self, port: int = MULTIPLAYER_LAN_PORT) -> bool:
        import socket
        self.stop()
        s = None
        try:
            s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
            s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            if hasattr(socket, "SO_REUSEPORT"):
                try:
                    s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEPORT, 1)
                except OSError:
                    pass
            s.setblocking(False)
            s.bind(("", port))
            self._sock = s
            return True
        except OSError:
            if s is not None:
                try:
                    s.close()
                except OSError:
                    pass
            return False

    def stop(self) -> None:
        if self._sock is not None:
            try:
                self._sock.close()
            except OSError:
                pass
            self._sock = None

    def poll(self, timeout: float = 5.0, now: Optional[float] = None) -> List[LanHost]:
        stamp = time.monotonic() if now is None else now
        if self._sock is not None:
            while True:
                try:
                    data, frm = self._sock.recvfrom(512)
                except (BlockingIOError, OSError):
                    break
                text = data.decode("utf-8", "ignore")
                host = parse_lan_beacon(text, frm[0], now=stamp)
                if host is not None:
                    self._hosts[f"{host.address}:{host.port}"] = host
        self._hosts = {k: v for k, v in self._hosts.items() if stamp - v.last_seen <= timeout}
        return sorted(self._hosts.values(), key=lambda h: (-h.last_seen, h.address))


class HostInfo(NamedTuple):
    answer: str
    level: str
    mode: str
    allow_mods: bool
    max_players: int


def _engine(folder: Path) -> Path:
    """The game's Engine folder, as DCoTE Recomp finds it (the case of the name can differ on Linux)."""
    if (folder / "Engine").is_dir():
        return folder / "Engine"
    for entry in folder.iterdir():
        if entry.name.lower() == "engine" and entry.is_dir():
            return entry
    return folder / "Engine"


# ---- PsyNet: room codes and the public list on psynet-server (#244) ----
PSYNET_SERVER = "2.31.227.157:27779"   # the community PsyNet server (coreydwillis/psynet-server), shared with Psychonauts
PSYNET_GAME = "dcote"                  # this game's ID on psynet-server
PSYNET_PORT = 27779
ROOM_WORDS = ("HOUSE", "DAGON", "REEF", "MARSH", "CRYPT", "ELDER", "YITH", "HYDRA", "DEVIL", "SHOAL", "ABYSS", "DEPTHS")
ROOM_CODE = re.compile(r"[A-Z]+-[0-9]{3}(-[0-9]{3})?")


class PublicRoom(NamedTuple):
    code: str
    players: int
    max_players: int
    mode: str
    level: str
    host: str
    password: bool
    name: str
    version: int

    def joinable(self) -> bool:
        return self.version == MULTIPLAYER_PROTOCOL and not self.password and self.players < self.max_players

    def summary(self) -> str:
        labels = dict(MULTIPLAYER_MODES)
        text = f"{self.host}: {self.players}/{self.max_players} in {self.level} ({labels.get(self.mode, self.mode)})"
        if self.version != MULTIPLAYER_PROTOCOL:
            text += ", another version of the launcher"
        elif self.password:
            text += ", password"
        elif self.players >= self.max_players:
            text += ", full"
        return text


def generate_room_code() -> str:
    import secrets
    return f"{secrets.choice(ROOM_WORDS)}-{secrets.randbelow(900) + 100}"


def parse_server(text: str):
    """"host:port" or "host" to (host, port), or None."""
    text = (text or "").strip()
    host, colon, port = text.rpartition(":")
    if not colon:
        host, port = text, str(PSYNET_PORT)
    if not host or not re.fullmatch(r"[A-Za-z0-9.\-]{1,63}", host) or not port.isdigit() or not 0 < int(port) < 65536:
        return None
    return host, int(port)


def parse_join_target(text: str, server: str = PSYNET_SERVER):
    """What the player typed in Join: ("room", code, server) for a room code or an invite "CODE@server",
    ("address", address) otherwise."""
    text = (text or "").strip()
    code, at, where = text.partition("@")
    if at and ROOM_CODE.fullmatch(code.upper()) and parse_server(where):
        return "room", code.upper(), where.strip()
    if ROOM_CODE.fullmatch(text.upper()):
        return "room", text.upper(), server
    return "address", text


def invite(room: str, server: str) -> str:
    """One string to paste in Join: the room and its server."""
    return f"{room}@{server}"


def parse_lobby(line: str):
    """One "PSYRELAY1|LOBBY|code|ip|port|players|max|mode|level|host|password|name|version" line of LIST3, or None.
    The server keeps "|" out of every field, so fields go by position; later servers may add fields after version."""
    parts = line.split("|")
    if parts[:2] != ["PSYRELAY1", "LOBBY"] or len(parts) < 13:
        return None
    try:
        return PublicRoom(parts[2], int(parts[5]), int(parts[6]), parts[7], parts[8], parts[9], parts[10] == "1",
                          parts[11], int(parts[12]))
    except ValueError:
        return None


def online_players_label(players: int) -> str:
    if players <= 0:
        return t("home_online_none")
    return t("home_online_one") if players == 1 else t("home_online_many", players)


def online_player_count(server: str = PSYNET_SERVER) -> Optional[int]:
    """Total players across public DCotE rooms, or None when the server did not answer."""
    rooms, problem = query_public_rooms(server, seconds=1.2)
    if problem is not None:
        return None
    return sum(max(0, r.players) for r in rooms)


def query_public_rooms(server: str = PSYNET_SERVER, seconds: float = 2.0):
    """The DCotE rooms in the server's public list (LIST3, psynet-server's docs/protocol.md): (rooms, None), or ([], why not)."""
    import select
    import socket
    parsed = parse_server(server)
    if not parsed:
        return [], f"The PsyNet server {server} isn't an address. Use host:port, such as {PSYNET_SERVER}."
    try:
        to = (socket.gethostbyname(parsed[0]), parsed[1])
    except (OSError, UnicodeError):
        return [], f"The PsyNet server {parsed[0]} can't be found."
    rooms, answered, terminal, count = {}, False, None, -1
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as s:
        # Datagrams can be lost: when LIST_END counts more rooms than arrived, ask once more and keep both answers
        for attempt in range(2):
            try:
                s.sendto(f"PSYRELAY1|LIST3|{PSYNET_GAME}".encode("ascii"), to)
            except OSError as e:
                return [], f"Can't reach the PsyNet server {server}: {e.strerror}."
            count, until = -1, time.monotonic() + seconds
            while time.monotonic() < until and count < 0:
                if not select.select([s], [], [], 0.05)[0]:
                    continue
                try:
                    d, frm = s.recvfrom(2048)
                except OSError:
                    continue
                if frm != to:
                    continue
                text = d.decode("utf-8", "replace")
                parts = text.split("|")
                if parts[:2] == ["PSYRELAY1", "LIST_CHALLENGE"] and len(parts) == 3:
                    answered = True
                    try:
                        s.sendto(f"PSYRELAY1|LIST3|{PSYNET_GAME}|{parts[2]}".encode("ascii", "replace"), to)
                    except OSError as e:
                        return [], f"Can't reach the PsyNet server {server}: {e.strerror}."
                elif parts[:2] == ["PSYRELAY1", "LOBBY"]:
                    answered = True
                    room = parse_lobby(text)
                    if room:
                        rooms[room.code] = room
                elif parts[:2] == ["PSYRELAY1", "LIST_END"]:
                    answered = True
                    count = int(parts[2]) if len(parts) > 2 and parts[2].isdigit() else len(rooms)
                elif len(parts) >= 2 and parts[0] == "PSYRELAY1" and parts[1] in (
                    "UNSUPPORTED_GAME", "UPDATE_REQUIRED", "ROOM_CLOSED", "INVALID_ROOM", "BLOCKED_NAME"
                ):
                    answered = True
                    terminal = parts[1]
                    break
            if terminal is not None or count < 0 or len(rooms) >= count:
                break
    if terminal == "UNSUPPORTED_GAME":
        return [], (f"The PsyNet server {server} doesn't take DCotE games. Its operator can add \"{PSYNET_GAME}\" "
                    f"to the server's games.")
    if terminal == "UPDATE_REQUIRED":
        return [], (f"This launcher version is too old for the PsyNet server {server}. Update DCoTE Launcher "
                    f"to view public games.")
    if terminal == "ROOM_CLOSED":
        return [], f"The requested room on {server} is closed."
    if terminal in ("INVALID_ROOM", "BLOCKED_NAME"):
        return [], f"The PsyNet server {server} rejected the request ({terminal})."
    if answered:
        return list(rooms.values()), None
    return [], (f"No answer from the PsyNet server {server}. It may be an older PsyNet server (before psynet-server "
                f"2.0), or UDP to it is blocked on this network.")


def multiplayer_session(role: str, name: str, address: str = "", difficulty: int = 2, friendly_fire: bool = False,
                        coop_enemies: bool = False, level: str = "01_HOUSE", mode: str = "coop",
                        allow_mods: bool = False, mods_active: bool = False, room: str = "", server: str = "",
                        listed: bool = False, room_name: str = "", weapon_set: str = "default",
                        score_limit: int = 0, time_limit: int = 0, lives: int = 0,
                        port: int = MULTIPLAYER_PORT, coop_slot: int = 0) -> str:
    """The session file the game reads at its start (mp_game.h in DCoTE Recomp): it goes straight into the level.
    difficulty: the host's, 1 easy to 4 mythos; players who join get it from the host. allow_mods: when off,
    everyone's mods are turned off while in multiplayer."""
    name = "".join(c for c in name.strip() if " " <= c <= "~" and c != "=")[:23] or "Player"
    valid_modes = {m[0] for m in MULTIPLAYER_MODES}
    mode = mode if mode in valid_modes else "coop"
    valid_weapons = {w[0] for w in MULTIPLAYER_WEAPONS}
    weapon_set = weapon_set if weapon_set in valid_weapons else "default"
    safe_port = port if 1024 <= port <= 65535 else MULTIPLAYER_PORT
    level = level if re.fullmatch(r"[A-Z0-9_]{1,23}", level or "") else "01_HOUSE"
    clean_room = "".join(c for c in room_name.strip() if " " <= c <= "~" and c not in "=|")[:48]
    lines = [f"role={role}"]
    if room and server:
        # PsyNet (#244): the room code on the server, in place of an address
        lines += [f"relay={server}", f"room={room}"]
        if role == "host":
            lines.append(f"listed={1 if listed else 0}")
    elif role == "join":
        lines.append(f"address={address}")
    lines += [f"port={safe_port}", f"name={name}", f"level={level}", f"mode={mode}",
              f"mods_active={1 if mods_active else 0}"]
    if role == "host":
        if clean_room:
            lines.append(f"server_name={clean_room}")
        lines.append(f"difficulty={difficulty if difficulty in (1, 2, 3, 4) else 2}")
        lines.append(f"allow_mods={1 if allow_mods else 0}")
        lines.append(f"friendly_fire={1 if friendly_fire else 0}")
        lines.append(f"coop_enemies={1 if coop_enemies else 0}")
        if mode == "coop" and coop_slot in (1, 2, 3):
            lines.append(f"coop_slot={coop_slot}")
        if weapon_set != "default":
            lines.append(f"weapon_set={weapon_set}")
        if mode in SCORE_LIMIT_MODES and score_limit > 0:
            lines.append(f"score_limit={score_limit}")
        if mode not in ("coop", "last_stand") and time_limit > 0:
            lines.append(f"time_limit={time_limit}")
        if mode == "elimination" and lives > 0:
            lines.append(f"lives={lives}")
    lines.append(f"created={int(time.time())}")
    return "\n".join(lines) + "\n"


def coop_save_slot_labels(folder: Path) -> list:
    """Display labels for New + Co-op save slots 1..3, reading coop-slotN.save headers if present."""
    labels = ["New (unsaved)"]
    for slot in (1, 2, 3):
        label = f"Slot {slot} (empty)"
        path = folder / f"coop-slot{slot}.save" if folder else None
        if path is not None and path.is_file():
            try:
                lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
                if lines and lines[0].strip() == "DCOTECOOPSAVE1":
                    info = {}
                    for ln in lines[1:]:
                        if "=" in ln and "\t" not in ln:
                            k, v = ln.split("=", 1)
                            info[k.strip()] = v.strip()
                    lvl = info.get("level", "")
                    ts = info.get("saved_at", "")
                    when = ""
                    if ts.isdigit():
                        try:
                            val = int(ts)
                            if 0 < val <= 253402300799:
                                when = time.strftime("%Y-%m-%d", time.gmtime(val))
                        except (ValueError, OverflowError, OSError):
                            when = ""
                    if lvl and when:
                        label = f"Slot {slot} ({lvl}, {when})"
                    elif lvl:
                        label = f"Slot {slot} ({lvl})"
                    else:
                        label = f"Slot {slot} (saved)"
                else:
                    label = f"Slot {slot} (unreadable)"
            except OSError:
                label = f"Slot {slot} (unreadable)"
        labels.append(label)
    return labels


def request_catchup(folder: Path) -> None:
    status = multiplayer_status(folder)
    if status.get("state") != "playing":
        raise LauncherError("Host or join a game and enter 01 House before using Teleport to Player.")
    if status.get("players", "").isdigit() and int(status["players"]) < 2:
        raise LauncherError("Nobody else is in the game yet.")
    (_engine(folder) / "multiplayer-catchup.txt").write_text(str(int(time.time())), encoding="ascii")


def multiplayer_status(folder: Path) -> dict:
    """What the game wrote about the session: state (waiting, starting, playing, refused, failed, ended), players..."""
    values = {}
    try:
        for line in (_engine(folder) / "multiplayer-status.txt").read_text(errors="replace").splitlines():
            key, _, value = line.partition("=")
            values[key.strip()] = value.strip()
    except OSError:
        pass
    return values


def check_host(address: str, port: int = MULTIPLAYER_PORT, seconds: float = 3.0):
    """Before Join: asks the host whether it is there, with the PING of mp_net.h. (None, HostInfo) when it
    answered, else (why not, None), for the player."""
    import errno
    import select
    import socket
    try:
        ip = socket.gethostbyname(address)
    except (OSError, UnicodeError):
        return f"The address {address} can't be found. Type the address the host's launcher shows.", None
    to = (ip, port)
    ping = b"DCMP" + bytes([MULTIPLAYER_PROTOCOL, 7, 0xFF, 0, 0, 0, 0, 0, 1, 0, 0, 0])
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as s:
        until = time.monotonic() + seconds
        sent = 0.0
        while time.monotonic() < until:
            if time.monotonic() - sent >= 0.25:
                try:
                    s.sendto(ping, to)
                except OSError as e:
                    if e.errno in (errno.EHOSTUNREACH, errno.ENETUNREACH):
                        return f"Can't send to {address}: {e.strerror}. Check that this computer is on the same network as the host.", None
                    if e.errno != errno.ECONNREFUSED:
                        return f"Can't send to {address}: {e.strerror}.", None
                sent = time.monotonic()
            if not select.select([s], [], [], 0.05)[0]:
                continue
            try:
                d, frm = s.recvfrom(512)
            except OSError:
                continue   # "port unreachable" from an earlier datagram: no host there yet
            if frm != to or len(d) < 16 or d[:4] != b"DCMP":
                continue
            if d[5] == 3 and len(d) == 17:
                if d[16] == 3:
                    return f"The host at {address} has another version of the launcher. Every player needs the same version.", None
                if d[16] == 1:
                    return f"The game at {address} is full.", None
                if d[16] == 5:
                    return f"The host at {address} does not allow mods. Turn off mods and try again.", None
                return f"The host at {address} refused to play together.", None
            if d[4] == MULTIPLAYER_PROTOCOL and d[5] == 8 and len(d) == 16 + 1 + 24 + 4:
                level = d[17:41].split(b"\0")[0].decode("ascii", "replace") or "01_HOUSE"
                on = f", on {('Easy', 'Normal', 'Hard', 'Mythos')[d[41] - 1]}" if 1 <= d[41] <= 4 else ""
                allow_mods = bool(d[42] & 1)
                mode_idx = d[43] if d[43] < len(MULTIPLAYER_MODES) else 0
                mode_id, mode_label = MULTIPLAYER_MODES[mode_idx]
                max_players = d[44] if d[44] > 0 else 8
                mods_note = "mods allowed" if allow_mods else "mods off"
                summary = f"{d[16]}/{max_players} {'player' if d[16] == 1 else 'players'} in {level} ({mode_label}, {mods_note}){on}"
                return None, HostInfo(summary, level, mode_id, allow_mods, max_players)
    return (f"No answer from a host at {address}. Check that the host has clicked Host and its game is running, that the "
            f"address is right, that everyone has this version of the launcher, and that the host's firewall lets the game "
            f"use UDP port {port}. Over the internet, the host forwards that port, or both use a VPN such as Tailscale."), None


def check_host_port(port: int = MULTIPLAYER_PORT):
    """Before Host: None when this computer can host, else why not."""
    import socket
    try:
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as s:
            s.bind(("", port))
        return None
    except OSError:
        return f"UDP port {port} is in use on this computer. Is a game already hosting here? Close it and try again."


def local_addresses() -> list:
    """This computer's IPv4 addresses on its networks, for the host to tell the others. Nothing is sent."""
    import socket
    found = []
    try:
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as s:
            s.connect(("10.255.255.255", 1))     # picks the network the default route uses, without sending
            found.append(s.getsockname()[0])
    except OSError:
        pass
    try:
        for info in socket.getaddrinfo(socket.gethostname(), None, socket.AF_INET):
            found.append(info[4][0])
    except OSError:
        pass
    return [a for i, a in enumerate(found) if not a.startswith(("127.", "169.254.", "0.")) and a not in found[:i]]


def innoextract() -> Path:
    return helpers() / "innoextract"


def included(program: Path) -> bool:
    return os.access(program, os.X_OK)


def data_folder() -> Path:
    """Saves and settings, as in game.c of DCoTE Recomp."""
    base = os.environ.get("XDG_DATA_HOME", "")
    return (Path(base) if base.startswith("/") else Path.home() / ".local/share") / "dcote-recomp"


class Job:
    """A thing that takes a while. It runs in a thread of its own, and cancel() stops the program that it started."""

    def __init__(self, progress: Callable[[float], None] = lambda _part: None, detail: Callable[[str], None] = lambda _text: None):
        self.progress, self.detail = progress, detail
        self._process: Optional[subprocess.Popen] = None
        self._lock = threading.Lock()
        self.cancelled = False

    def cancel(self) -> None:
        with self._lock:
            self.cancelled = True
            if self._process:
                self._process.terminate()

    def check(self) -> None:
        if self.cancelled:
            raise Cancelled()

    def run(self, command: List[str], on_text: Callable[[str], None] = lambda _text: None):
        """Runs a program and returns its exit status and the last part of its output. on_text gets the output as it comes."""
        with self._lock:
            self.check()
            self._process = subprocess.Popen([str(c) for c in command], stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        tail = ""
        try:
            while chunk := self._process.stdout.read1(65536):
                text = chunk.decode("utf-8", "replace")
                tail = (tail + text)[-20000:]
                on_text(text)
            status = self._process.wait()
        finally:
            with self._lock:
                process, self._process = self._process, None
            process.stdout.close()
        self.check()
        return status, tail


# ---- the game ----

def prepare(folder: Path, job: Job) -> None:
    """Makes the game code for this computer from the player's copy. It's quick when that's already done."""
    def on_text(text):
        found = re.findall(r"progress ([0-9.]+)", text)
        if found:
            job.progress(min(float(found[-1]), 1.0))
    status, tail = job.run([recomp(), "--prepare", folder], on_text)
    if status:
        reasons = [line[6:] for line in tail.splitlines() if line.startswith("error ")]
        raise LauncherError(reasons[-1] if reasons else t("mac_prepare_failed", status))


def start(folder: Path, session: Optional[str] = None) -> subprocess.Popen:
    """Starts the game. It shows its own errors, and keeps its log. The game holds a lock until it ends, see running().
    session: a multiplayer session (multiplayer_session); without one, a session left from an earlier start is deleted."""
    import fcntl
    engine = _engine(folder)
    (engine / "multiplayer-status.txt").unlink(missing_ok=True)
    if session:
        (engine / "multiplayer-session.txt").write_text(session)
    else:
        (engine / "multiplayer-session.txt").unlink(missing_ok=True)
    data_folder().mkdir(parents=True, exist_ok=True)
    log = data_folder() / "game.log"
    if log.exists():                          # failure() reads only the log of this start
        os.replace(log, data_folder() / "game.log.prev")
    with open(_lock_file(), "w") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        return subprocess.Popen([str(recomp()), "CoCMainWin32.exe", str(folder)], stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                                stderr=subprocess.DEVNULL, start_new_session=True, pass_fds=[lock.fileno()])


def failure(status: int) -> Optional[str]:
    """Why the game ended, from its log, or None when the player quit. The game's own code can end with any status, and it
    can stop with a message and the status 0, for example when it has no graphics."""
    try:
        log = (data_folder() / "game.log").read_text(errors="replace")[-200000:]
    except OSError:
        log = ""
    said = re.findall(r"^(?:\[rt\] fatal|\[user32\] MessageBox \"[^\"\n]*\"): (.+)", log, re.M)
    quit_itself = re.search(r"^\[(?:crt\] _?exit\(|k32\] (?:TerminateProcess|ExitProcess)|rt\] guest entry point returned)", log, re.M)
    started = re.search(r"^\[d3d9\] \d+x\d+, ", log, re.M)
    if status >= 0 and (quit_itself or not status) and (started or not said):
        return None
    if said:
        return said[-1].strip()
    crash = re.findall(r"^\[rt\] (signal .+)", log, re.M)
    if crash:
        return crash[-1]
    lines = [line.strip() for line in log.splitlines() if line.strip()]
    return f"{lines[-1] if lines else recomp().name} ({status})"


def _lock_file() -> Path:
    return data_folder() / "running.lock"


def _locked() -> bool:
    import fcntl
    try:
        with open(_lock_file()) as lock:
            fcntl.flock(lock, fcntl.LOCK_SH | fcntl.LOCK_NB)
    except BlockingIOError:
        return True
    except OSError:
        pass
    return False


def running() -> bool:
    """The game runs already, for example when the launcher was closed and opened again. In a Flatpak the launcher doesn't
    see the processes of its earlier start, but it sees the lock."""
    if _locked():
        return True
    for link in Path("/proc").glob("[0-9]*/exe"):
        try:
            if os.path.basename(os.readlink(link)) == "DCoTERecomp":
                return True
        except OSError:
            pass
    return False


# ---- mod packs ----

def mods(folder: Path, arguments: List[str], job: Job) -> List[str]:
    """Runs dcotemod. Returns the errors that it reports; none: everything worked."""
    def on_text(text):
        lines = [line.strip() for line in text.splitlines() if line.strip()]
        if lines:
            job.detail(lines[-1])
    status, tail = job.run([dcotemod(), "mods", *arguments, "--game", folder], on_text)
    lines = tail.splitlines()
    errors = [line[7:] for line in lines if line.startswith("ERROR: ")]
    return ["\n".join(lines[-3:])] if status and not errors else errors


def need_applying(folder: Path) -> bool:
    """Also without a pack that is on: the files of packs that were turned off go away."""
    return included(dcotemod()) and ((folder / "mods/.modpacks.txt").exists() or any(p.enabled for p in modpacks.list_packs(folder)))


def pack_id(zip_file: Path) -> Optional[str]:
    """The ID of the pack in a .zip, which has modpack.json at the top or in one folder."""
    import json
    try:
        with zipfile.ZipFile(zip_file) as z:
            names = [n for n in z.namelist() if n.replace("\\", "/").split("/")[-1].lower() == "modpack.json" and n.count("/") <= 1]
            if not names or z.getinfo(min(names, key=len)).file_size > 4 << 20:
                return None
            name = min(names, key=len)
            doc = json.loads(z.read(name).decode("utf-8-sig"))
            return str(doc.get("id") or (name.split("/")[0] if "/" in name else zip_file.stem))
    except (OSError, ValueError, AttributeError, zipfile.BadZipFile, zlib.error, KeyError, RuntimeError):
        return None


# ---- GOG's offline backup installer ----

def unpack(installer: Path, games: Path, job: Job) -> Path:
    """Takes the game out of the installer, into a new folder in `games`, and returns it. innoextract reads the files without
    running the installer. Nothing is left behind when it fails or is cancelled."""
    work = games / ".DCoTE unpacking"
    shutil.rmtree(work, ignore_errors=True)
    work.mkdir(parents=True)

    def on_text(text):
        found = re.findall(r"([0-9.]+)%", text)
        if found:
            job.progress(min(float(found[-1]) / 100, 1.0))
    try:
        status, tail = job.run([innoextract(), "--extract", "--exclude-temp", "--progress=1", "--color=0", "--output-dir", work, installer], on_text)
        if status:
            raise LauncherError(_unpack_reason(tail))
        folder = next(iter(game.game_folders(work, 3, set())), None)
        if folder is None:
            raise LauncherError(t("mac_unpack_not_game"))
        target, number = games / "DCoTE", 2
        while target.exists():
            target, number = games / f"DCoTE {number}", number + 1
        folder.rename(target)
        return target
    finally:
        shutil.rmtree(work, ignore_errors=True)


def _unpack_reason(output: str) -> str:
    """innoextract's own message, such as a full disk, or that this isn't the installer."""
    lines = [line.strip() for line in re.sub(r"\x1b\[[0-9;]*[A-Za-z]", "\n", output).replace("\r", "\n").splitlines()]
    lines = [line for line in lines if line and not line.startswith(("[", "Done with", "- "))]
    return lines[-1] if lines and "Not a supported" not in lines[-1] else t("mac_unpack_not_game")


# ---- updates ----

class Release(NamedTuple):
    version: str
    page: str
    setup: object = None                      # selfupdate.Asset: the Linux download that the launcher can install


def newest_release():
    """The newest Release that has a file like this one, or None. Asks GitHub; nothing about the player is sent."""
    import json
    import urllib.request
    from . import selfupdate
    repo = data.product()["repo"]
    owner = repo.replace("https://github.com/", "https://api.github.com/repos/")
    request = urllib.request.Request(owner + "/releases/latest", headers={"User-Agent": "DCoTE-Launcher"})
    with urllib.request.urlopen(request, timeout=15) as answer:
        doc = json.load(answer)
    page = str(doc["html_url"])
    if not page.startswith(repo + "/"):       # it opens in the browser
        raise ValueError(page)
    kind = "_SteamOS_Bazzite." if os.environ.get("FLATPAK_ID") else "_Linux."
    if not any(kind in str(a.get("name")) for a in doc.get("assets", [])):
        return None                           # a release can be for another system only
    setup = None if os.environ.get("FLATPAK_ID") else selfupdate.setup_asset(doc, repo)
    return Release(str(doc["tag_name"]).lstrip("v"), page, setup)


def is_newer(a: str, b: str) -> bool:
    """0.10.0 is newer than 0.9.1"""
    def parts(v):
        return [int(n) for n in re.findall(r"\d+", v)]
    return parts(a) > parts(b)
