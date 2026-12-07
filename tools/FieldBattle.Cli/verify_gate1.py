"""Audit traces produced by --gate1 <directory> all --trace."""
import json
import sys
from collections import Counter
from pathlib import Path


def verify_arrival(header):
    fixture = Path(__file__).resolve().parents[2] / "docs/reports/gate1/xinzheng-baseline.json"
    baseline = json.loads(fixture.read_text())
    arrival = dict(header["input"])
    if arrival.pop("Defender") is not None or arrival.pop("DefenseTargetTicks") != 0:
        raise ValueError("Frozen Xinzheng field encounter acquired a defense objective")
    # New report metadata identifies the guard and rules revision.
    arrival["RulesVersion"] = baseline["input"]["RulesVersion"]
    for side in ("Player", "Enemy"):
        arrival[side] = dict(arrival[side])
        arrival[side].pop("CommanderGuardId")
    if arrival != baseline["input"]:
        raise ValueError("Campaign arrival differs from the original Xinzheng input")
    for key in ("Units", "Tactics"):
        old = baseline["rules"][key]
        current = header["rules"][key]
        if isinstance(old, dict):
            current = {field: current[field] for field in old}
        if current != old:
            raise ValueError(f"Xinzheng baseline {key} changed")


def audit(path, row):
    with path.open() as stream:
        header = json.loads(next(stream))
        snapshot = header["input"]
        if (row["id"], row["mode"], row["Seed"]) == ("XZ", "自动", 1013):
            verify_arrival(header)
        if snapshot["Seed"] != row["Seed"] or snapshot["Commands"] != row["Commands"]:
            raise ValueError(f"{path.name} unexpected seed or command stream")
        ranges = {unit["Unit"]: unit["Range"] for unit in header["rules"]["Units"]}
        tactics = header["rules"]["Tactics"]
        soldiers = {
            squad["Id"]: squad["Soldiers"]
            for side in ("Player", "Enemy")
            for squad in snapshot[side]["Squads"]
        }
        initial = soldiers.copy()
        positions = {}
        settled = Counter()
        attacks = ticks = 0
        for line in stream:
            event = json.loads(line)
            if event.get("phase") == "移动与增援后":
                positions[event["Id"]] = event
            elif event.get("kind") == "damage":
                if event["Kind"] != "Stone":
                    source = positions[event["source"]]
                    target = positions[event["target"]]
                    for squad in (source, target):
                        if (squad["Tick"] != event["Tick"] or squad["Soldiers"] <= 0 or squad["Routed"]
                                or squad["Flight"] != "None" or squad["state"] in ("预备", "隐蔽")):
                            raise ValueError(f"{path.name} tick {event['Tick']} unavailable squad")
                    dx = max(0, abs(source["X"] - target["X"]) - 2 * tactics["HalfWidth"])
                    dy = max(0, abs(source["Y"] - target["Y"]) - 2 * tactics["HalfDepth"])
                    if (source["Side"] == target["Side"] or source["state"] in ("撤退", "回撤")
                            or dx + dy > ranges[source["Unit"]] + 1e-9):
                        raise ValueError(f"{path.name} tick {event['Tick']} invalid ordinary attack")
                settled[event["target"]] += event["settled"]
                attacks += 1
            elif "step" in event:
                ticks += 1
                if event["step"]["Tick"] != ticks:
                    raise ValueError(f"{path.name} discontinuous clock")
                if Counter(s["Id"] for s in event["squads"]) != Counter(initial.keys()):
                    raise ValueError(f"{path.name} tick {ticks} incomplete formations")
                for squad in event["squads"]:
                    key = squad["Id"]
                    if soldiers[key] - squad["Soldiers"] != settled[key]:
                        raise ValueError(f"{path.name} tick {ticks} {key} unsettled loss")
                    soldiers[key] = squad["Soldiers"]
                settled.clear()
        if event != row:
            raise ValueError(f"{path.name} trace and matrix summary disagree")
        report = event["report"]
        if report["ElapsedTicks"] != ticks:
            raise ValueError(f"{path.name} missing final tick")
        for army in report["Armies"]:
            for squad in army["Squads"]:
                allocation = sum(squad[k] for k in ("Returned", "Dead", "Captured", "Escaped", "LightWounded", "HeavyWounded"))
                if allocation != initial.pop(squad["Id"]):
                    raise ValueError(f"{path.name} final ledger {squad['Id']}")
        if initial:
            raise ValueError(f"{path.name} missing squad ledger")
        return ticks, attacks


def main(directory):
    rows = [json.loads(row) for row in (directory / "results.jsonl").read_text().splitlines()]
    scenarios = [f"B{i:02d}" for i in range(1, 10)] + ["XZ"]
    controls = {
        "B02": ["迎骑反击"], "B03": ["拒马疑兵"], "B04": ["野战对照", "无林坚守"],
        "B07": ["满精力对照", "轮换"], "B08": ["骑队护帅", "骑队护帅·鸣金"], "XZ": ["迟攻"],
    }
    expected = set()
    for case in scenarios:
        first_seed = 1013 if case == "XZ" else 1011
        for mode in ["自动", "失策", "进取", "双AI委托"] + controls.get(case, []):
            expected.update((case, mode, seed) for seed in range(first_seed, first_seed + 3))
    actual = Counter((r["id"], r["mode"], r["Seed"]) for r in rows)
    if actual != Counter(expected):
        raise ValueError("Incomplete, duplicate or unexpected scenario/mode/seed; run all --trace")
    ticks = attacks = 0
    for row in rows:
        path = directory / "{id}-{mode}-{Seed}.jsonl".format(**row)
        duration, samples = audit(path, row)
        if row["id"] == "B01" and row["mode"] in ("自动", "双AI委托") and row["report"]["Outcome"] != "PlayerVictory":
            raise ValueError(f"{path.name} equal-quality numerical advantage regression")
        if row["mode"] == "骑队护帅·鸣金" and (duration != 41 or row["report"]["DecisionTick"] != 40):
            raise ValueError(f"{path.name} player recall did not end pursuit")
        ticks += duration
        attacks += samples
    print(f"PASS {len(rows)} battles, {ticks} ticks, {attacks} sampled hits; targets, losses and final ledgers verified")


if __name__ == "__main__":
    main(Path(sys.argv[1]))
