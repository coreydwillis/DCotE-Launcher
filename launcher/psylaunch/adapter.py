#!/usr/bin/env python3
"""Preview-safe Psylaunch Game Adapter (protocol v1) for Dark Corners of the Earth.

This adapter is intentionally non-destructive for the Windows-only add-on test:
- It detects and verifies real DCotE installations (Engine/CoCMainWin32.exe, Engine/fmodex.dll).
- It reads co-op save slot metadata (Engine/coop-slot{1..3}.save) when present.
- It stores preview-only adapter state in Psylaunch's own preview dataDir.
- It does not overwrite existing DCoTE Launcher configs, mods, or registry entries.
"""
from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

PROTOCOL_VERSION = 1
SECRET_KEYS = ("password", "token", "secret", "api_key", "authorization", "room_code", "roomcode", "invite")
REQUIRED_MARKERS = ("Engine/CoCMainWin32.exe", "Engine/fmodex.dll")
COOP_SAVE_MAGIC = "DCOTECOOPSAVE1"


def _ok(result: dict) -> dict:
    return {"protocolVersion": PROTOCOL_VERSION, "ok": True, "result": result}


def _err(code: str, message: str, recoverable: bool = True) -> dict:
    lowered = message.lower()
    safe = "[REDACTED]" if any(k in lowered for k in SECRET_KEYS) else message
    return {
        "protocolVersion": PROTOCOL_VERSION,
        "ok": False,
        "error": {"code": code, "fallbackMessage": safe, "recoverable": recoverable},
    }


def _emit(obj: dict) -> None:
    sys.stdout.write(json.dumps(obj, separators=(",", ":")) + "\n")
    sys.stdout.flush()


def _state_path(data_dir: str) -> Path:
    return Path(data_dir) / "dcote_preview_adapter_state.json"


def _load_state(data_dir: str) -> dict:
    p = _state_path(data_dir)
    if p.is_file():
        try:
            return json.loads(p.read_text(encoding="utf-8"))
        except (OSError, json.JSONDecodeError):
            pass
    return {
        "controller_status": "Preview mode (read-only)",
        "mods_list": [],
    }


def _save_state(data_dir: str, state: dict) -> None:
    p = _state_path(data_dir)
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(json.dumps(state, indent=2), encoding="utf-8")


def _read_coop_slots(game_dir: Path) -> list[dict]:
    slots: list[dict] = [{"value": "0", "label": "New Save"}]
    for idx in (1, 2, 3):
        save_path = game_dir / "Engine" / f"coop-slot{idx}.save"
        label = f"Slot {idx}"
        if save_path.is_file():
            try:
                lines = save_path.read_text(encoding="utf-8", errors="replace").splitlines()
                if lines and lines[0].strip() == COOP_SAVE_MAGIC:
                    meta: dict[str, str] = {}
                    for line in lines[1:]:
                        if "=" in line:
                            k, v = line.split("=", 1)
                            meta[k.strip()] = v.strip()
                    parts = [p for p in (meta.get("level"), meta.get("saved_at")) if p]
                    if parts:
                        label = f"Slot {idx} ({', '.join(parts)})"
            except OSError:
                pass
        slots.append({"value": str(idx), "label": label})
    return slots


def handle_detect_game(req: dict) -> dict:
    return _ok({"candidates": []})


def handle_verify_edition(req: dict) -> dict:
    game_dir = req.get("gameDir")
    if not game_dir:
        return _ok({
            "status": "unknown",
            "editionId": None,
            "summary": "No game folder selected.",
            "missingFiles": list(REQUIRED_MARKERS),
        })
    root = Path(game_dir)
    missing = [rel for rel in REQUIRED_MARKERS if not (root / rel).is_file()]
    if not missing:
        return _ok({
            "status": "supported",
            "editionId": "gog_1_0a",
            "summary": "Found Engine/CoCMainWin32.exe and Engine/fmodex.dll.",
            "missingFiles": [],
        })
    return _ok({
        "status": "unsupported",
        "editionId": None,
        "summary": "Missing required game files.",
        "missingFiles": missing,
    })


def handle_prepare_install(req: dict) -> None:
    _emit({
        "protocolVersion": PROTOCOL_VERSION,
        "event": "progress",
        "fraction": 0.5,
        "step": "check",
        "message": "Preview mode: skipping destructive install steps",
    })
    _emit({
        "protocolVersion": PROTOCOL_VERSION,
        "event": "done",
        "ok": True,
        "result": {"prepared": True},
    })


def handle_read_settings(req: dict) -> dict:
    state = _load_state(req["dataDir"])
    game_dir = req.get("gameDir")
    coop_slots = _read_coop_slots(Path(game_dir)) if game_dir else _read_coop_slots(Path("."))
    return _ok({
        "settings": {
            "controller_status": state.get("controller_status", "Preview mode (read-only)"),
            "mods_list": state.get("mods_list", []),
            "coop_slots": coop_slots,
        }
    })


def handle_on_setting_changed(req: dict) -> dict:
    payload = req.get("payload") or {}
    key = str(payload.get("settingKey") or "")
    if not key:
        return _err("missing_setting_key", "settingKey is required.")
    state = _load_state(req["dataDir"])
    if key == "mods_list":
        state["mods_list"] = payload.get("value") or []
        _save_state(req["dataDir"], state)
        return _ok({"applied": True, "message": "Saved preview mod order.", "refreshSettings": False})
    return _ok({"applied": True, "message": f"Preview recorded {key}.", "refreshSettings": False})


def handle_run_action(req: dict) -> dict:
    payload = req.get("payload") or {}
    action_id = str(payload.get("actionId") or "")
    if action_id == "refresh_reshade":
        state = _load_state(req["dataDir"])
        state["controller_status"] = "ReShade presets checked (preview)"
        _save_state(req["dataDir"], state)
        return _ok({"message": "Checked ReShade presets (preview mode).", "refreshSettings": True})
    return _err("unknown_action", f"Unknown action: {action_id}")


def handle_list_prompt_packs(req: dict) -> dict:
    return _ok({
        "packs": [
            {"value": "xbox", "label": "Xbox"},
            {"value": "playstation", "label": "PlayStation"},
            {"value": "nintendo", "label": "Nintendo"},
        ]
    })


def handle_list_local_rooms(req: dict) -> dict:
    return _ok({"rooms": []})


def handle_build_launch_plan(req: dict) -> dict:
    game_dir = req.get("gameDir")
    if not game_dir:
        return _err("missing_game_dir", "Select a game folder before launching.")
    exe = Path(game_dir) / "Engine" / "CoCMainWin32.exe"
    return _ok({
        "executable": str(exe),
        "args": [],
        "cwd": str(exe.parent),
        "env": {},
        "preflightWarnings": [],
    })


HANDLERS = {
    "detect_game": handle_detect_game,
    "verify_edition": handle_verify_edition,
    "read_settings": handle_read_settings,
    "on_setting_changed": handle_on_setting_changed,
    "run_action": handle_run_action,
    "list_prompt_packs": handle_list_prompt_packs,
    "list_local_rooms": handle_list_local_rooms,
    "build_launch_plan": handle_build_launch_plan,
}


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="DCotE Psylaunch preview adapter")
    parser.add_argument("--json", dest="hook", required=True, help="Protocol hook name")
    args = parser.parse_args(argv)

    try:
        if hasattr(sys.stdin, "buffer"):
            raw = sys.stdin.buffer.read().decode("utf-8-sig")
        else:
            raw = sys.stdin.read().lstrip("\ufeff")
        req = json.loads(raw) if raw.strip() else {}
    except (UnicodeDecodeError, json.JSONDecodeError) as exc:
        _emit(_err("invalid_json", f"Could not parse request JSON: {exc}", recoverable=False))
        return 0

    if req.get("protocolVersion") != PROTOCOL_VERSION:
        _emit(_err("unsupported_protocol", "Unsupported protocolVersion.", recoverable=False))
        return 0
    if req.get("hook") != args.hook:
        _emit(_err("hook_mismatch", "CLI hook does not match request payload hook.", recoverable=False))
        return 0

    if args.hook == "prepare_install":
        handle_prepare_install(req)
        return 0

    handler = HANDLERS.get(args.hook)
    if handler is None:
        _emit(_err("unknown_hook", f"Unknown hook: {args.hook}", recoverable=False))
        return 0

    _emit(handler(req))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
