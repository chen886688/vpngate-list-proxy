#!/usr/bin/env python3
"""Fetch VPN Gate's official L2TP/IPsec table and atomically publish servers.json."""
from __future__ import annotations

import html
import json
import re
import sys
import tempfile
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

SOURCE_URL = "https://www.vpngate.net/cn/"
OUTPUT = Path(__file__).resolve().parent / "servers.json"


def text_only(fragment: str) -> str:
    value = re.sub(r"<[^>]+>", " ", fragment)
    return re.sub(r"\s+", " ", html.unescape(value)).strip()


def fetch_html() -> str:
    request = urllib.request.Request(
        SOURCE_URL,
        headers={"User-Agent": "Mozilla/5.0 (compatible; VpnGateListMirror/1.0)"},
    )
    with urllib.request.urlopen(request, timeout=30) as response:
        raw = response.read()
        charset = response.headers.get_content_charset() or "utf-8"
    return raw.decode(charset, errors="replace")


def parse_servers(page: str) -> list[dict]:
    table_pattern = re.compile(
        r"<table\b[^>]*\bid\s*=\s*['\"]vg_hosts_table_id['\"][^>]*>(.*?)</table>",
        re.I | re.S,
    )
    server_table = None
    for match in table_pattern.finditer(page):
        body = match.group(1)
        if re.search(r"国家\s*/\s*地区", body) and re.search(r"L2TP/IPsec", body, re.I):
            server_table = body
            break
    if server_table is None:
        raise RuntimeError("Official page did not contain the expected L2TP/IPsec server table")

    result: list[dict] = []
    for row in re.finditer(r"<tr\b[^>]*>(.*?)</tr>", server_table, re.I | re.S):
        cells = re.findall(r"<td\b[^>]*>(.*?)</td>", row.group(1), re.I | re.S)
        if len(cells) < 8:
            continue
        # On VPN Gate's table, cell 5 indicates L2TP/IPsec availability.
        if not re.search(r"yes_33\.png", cells[5], re.I):
            continue

        ip_match = re.search(
            r"(?<!\d)(?:\d{1,3}\.){3}\d{1,3}(?!\d)", text_only(cells[1])
        )
        if not ip_match:
            continue
        quality = text_only(cells[3])
        sessions_text = text_only(cells[2])
        ping_match = re.search(r"Ping\s*:\s*(\d+)\s*ms", quality, re.I)
        speed_match = re.search(r"([\d,.]+)\s*Mbps", quality, re.I)
        sessions_match = re.search(r"(\d+)\s*会话", sessions_text)
        uptime_match = re.search(r"(\d+)\s*天", sessions_text)
        speed = 0.0
        if speed_match:
            try:
                speed = float(speed_match.group(1).replace(",", ""))
            except ValueError:
                pass
        result.append({
            "country": text_only(cells[0]),
            "ip": ip_match.group(0),
            "ping": int(ping_match.group(1)) if ping_match else 0,
            "speed": speed,
            "sessions": int(sessions_match.group(1)) if sessions_match else 0,
            "uptimeDays": int(uptime_match.group(1)) if uptime_match else None,
            "sourceRank": len(result) + 1,
            "l2tpIpsec": True,
        })

    if not result:
        raise RuntimeError("No L2TP/IPsec servers parsed; leaving previous list unchanged")
    def norm_low(value, low, high):
        return 1.0 if high <= low else max(0.0, min(1.0, (high - value) / (high - low)))

    def norm_high(value, low, high):
        return 1.0 if high <= low else max(0.0, min(1.0, (value - low) / (high - low)))

    pings = [server["ping"] for server in result]
    speeds = [server["speed"] for server in result]
    sessions = [server["sessions"] for server in result]
    ranks = [server["sourceRank"] for server in result]
    for server in result:
        server["compositeScore"] = round(100 * (
            0.40 * norm_low(server["ping"], min(pings), max(pings)) +
            0.35 * norm_high(server["speed"], min(speeds), max(speeds)) +
            0.15 * norm_low(server["sessions"], min(sessions), max(sessions)) +
            0.10 * norm_low(server["sourceRank"], min(ranks), max(ranks))), 6)
    result.sort(key=lambda server: (-server["compositeScore"], server["sourceRank"]))
    return result[:15]


def main() -> None:
    servers = parse_servers(fetch_html())
    payload = {
        "source": SOURCE_URL,
        "updatedAtUtc": datetime.now(timezone.utc).isoformat(timespec="seconds"),
        "sortOrder": "composite-score",
        "servers": servers,
    }
    encoded = json.dumps(payload, ensure_ascii=False, indent=2) + "\n"
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile("w", encoding="utf-8", dir=OUTPUT.parent, delete=False) as tmp:
        tmp.write(encoded)
        temporary = Path(tmp.name)
    temporary.replace(OUTPUT)
    print(f"Wrote {len(servers)} L2TP/IPsec servers to {OUTPUT}")
    for server in servers:
        print(server["ip"])


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        raise
