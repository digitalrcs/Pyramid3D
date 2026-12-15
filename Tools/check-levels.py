"""Rebuild the campaign and exercise validation, backup and rollback on fixtures."""
import json
from pathlib import Path
import sys
import tempfile
from unittest.mock import patch

from check_progression import check_campaign

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "ArtSource"))
import rebuild_levels as campaign


def require(truth, label):
    if not truth:
        raise AssertionError(label)


def main():
    source = campaign.build()
    require(not campaign.compare(source, campaign.LIVE), "Campaign drift")
    check_campaign([campaign.read(campaign.LIVE / name) for name in source])
    for edit, expected in (
        (lambda d: d["rooms"].pop(), "16 rooms"),
        (lambda d: d["exits"][0].update(to="unknown"), "invalid exit"),
        (lambda d: next(q for q in d["puzzles"] if q.get("options")).update(answer=["invalid"]), "invalid choice"),
        (lambda d: d["rooms"][0]["items"].append("healing potion"), "potion balance"),
        (lambda d: d["rooms"][0]["items"].append(d["relics"][0]), "each relic"),
    ):
        data = json.loads(source["level1.json"])
        edit(data)
        try:
            campaign.validate(data)
        except ValueError as e:
            require(expected in str(e), str(e))
        else:
            raise AssertionError("Accepted " + expected)
    with tempfile.TemporaryDirectory() as folder:
        fixture = Path(folder)
        live = fixture / "test"
        live.mkdir()
        for name in source:
            (live / name).write_text('{"fixture":true}', encoding="utf-8")
        require(len(campaign.compare(source, live)) == 6, "Detect drift in all levels")
        real_replace = campaign.os.replace

        def fail_third(src, dest):
            if dest.name == "level3.json":
                raise OSError("Simulated write failure")
            real_replace(src, dest)

        with patch.object(campaign.os, "replace", fail_third):
            try:
                campaign.replace(source, live, fixture)
            except OSError as exc:
                require("Simulated" in str(exc), "Unexpected write error")
            else:
                raise AssertionError("Failure did not propagate")
        require(all(campaign.read(live/name) == {"fixture": True} for name in source), "Restore partial update")
        campaign.replace(source, live, fixture)
        require(not campaign.compare(source, live), "Publish validation")
        require(all(campaign.read(backup/name) == {"fixture": True}
                    for backup in fixture.glob("Levels-before-*") for name in source), "Backup validation")
    print("PASS campaign, five invalid fixtures, six-file diff, simulated mid-update failure and recovery")


if __name__ == "__main__":
    main()
