"""Read-only comparison of a RailwayAtlas release DB against its original GTFS ZIP."""

import csv
import io
import sqlite3
import sys
from collections import defaultdict
from pathlib import Path
from zipfile import ZipFile


def check(ok, message):
    if not ok:
        raise ValueError(message)


def minutes(text, previous):
    hour, minute, second = map(int, text.split(":"))
    check(hour >= 0 and 0 <= minute < 60 and second == 0, "Unexpected time: " + text)
    value = hour * 60 + minute
    while value < previous:
        value += 1440
    return value


def compare(feed, db, day):
    def rows(name):
        with feed.open(name + ".txt") as stream:
            yield from csv.DictReader(io.TextIOWrapper(stream, encoding="utf-8-sig", newline=""))

    check(db.execute("pragma integrity_check").fetchall() == [("ok",)], "Integrity check failed")
    check(not db.execute("pragma foreign_key_check").fetchall(), "Foreign key errors")
    check(db.execute("pragma user_version").fetchone() == (1,), "Unsupported schema")
    version = next(rows("feed_info"))["feed_version"]
    date, tag = db.execute("select date,version from meta").fetchone()
    check(date == day and tag.startswith(f"GitHub gtfs-{version}-"), "Wrong snapshot")
    stations = dict(db.execute("select code,name from station where province <> '未提供区划'"))
    check(len(stations) == db.execute("select count(*) from station").fetchone()[0], "Unmatched geography")
    source = {}
    for row in rows("stops"):
        code = row["stop_id"]
        source[code] = {"HAI": "ENH", "UUH/": "UUH"}.get(code, code)
        check(stations.get(source[code]) == row["stop_name"], "Station mismatch: " + code)
    active = {r["service_id"] for r in rows("calendar_dates")
              if r["date"] == day and r["exception_type"] == "1"}
    labels = {r["route_id"]: r["route_short_name"] for r in rows("routes")}
    changes = defaultdict(dict)
    if "train_numbers.txt" in feed.namelist():
        for r in rows("train_numbers"):
            changes[r["trip_id"]][int(r["start_sequence"])] = r["train_number"]
    schedule = defaultdict(dict)
    for r in rows("stop_times"):
        trip, seq = r["trip_id"], int(r["stop_sequence"])
        check(seq not in schedule[trip], "Duplicate sequence: " + trip)
        schedule[trip][seq] = (source[r["stop_id"]], r["arrival_time"], r["departure_time"])

    actual = defaultdict(list)
    for trip, *call in db.execute("select id,seq,code,arr,dep,number from stop order by id,seq"):
        actual[trip].append(tuple(call))
    trains = dict(db.execute("select id,numbers from trip"))
    seen, total = set(), 0
    for r in rows("trips"):
        if r["service_id"] not in active:
            continue
        total += 1
        trip = r["trip_id"]
        stops = schedule[trip]
        check(len(stops) >= 2 and changes[trip].keys() <= stops.keys(), "Invalid stops: " + trip)
        label = labels.get(r["route_id"]) or r["trip_short_name"]
        number = (r["trip_short_name"] or label.split("/")[0]) if changes[trip] else label
        calls, previous = [], 0
        for i, (seq, (code, arrival, departure)) in enumerate(sorted(stops.items())):
            number = changes[trip].get(seq, number)
            arrive = minutes(arrival, previous) if i else None
            depart = minutes(departure, arrive if i else 0) if i < len(stops)-1 else None
            previous = depart if depart is not None else arrive
            calls.append((i, code, arrive, depart, number))
        key = tuple(calls)
        if key in seen:
            continue
        seen.add(key)
        numbers = "/".join(dict.fromkeys(n for call in calls for n in call[-1].split("/")))
        check(trains.pop(trip, None) == numbers, "Trip mismatch: " + trip)
        check(actual.pop(trip, None) == calls, "Stop mismatch: " + trip)
    check(seen and not trains and not actual, "Empty snapshot or extra records")
    print(f"{day}: {len(seen)} trips, {sum(map(len, seen))} stops, "
          f"{total-len(seen)} duplicates removed, {sum(c[-1][2] >= 1440 for c in seen)} overnight. OK")


if __name__ == "__main__":
    archive, database, date = sys.argv[1:]
    with ZipFile(archive) as feed:
        db = sqlite3.connect(Path(database).resolve().as_uri() + "?mode=ro", uri=True)
        try:
            compare(feed, db, date)
        finally:
            db.close()
