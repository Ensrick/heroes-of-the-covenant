"""Who spends the time of the thread that plays: own time by function, and for the slowest ones which functions of the game call them."""
import collections, json, re, sys

data = json.load(open(sys.argv[1], encoding="utf8"))
names = [frame["name"] for frame in data["shared"]["frames"]]


def short(name):
    name = re.sub(r"\(.*", "", name)
    name = re.sub(r"^.*?!", "", name)
    return name.replace("Covenant.Core.", "").replace("Campaigns.", "").replace("System.Collections.Generic.", "").replace("System.Linq.", "")


ours = ["Covenant" in name for name in names]
isPlay = [("CastleReport" in name and "Play" in name) for name in names]
own, callers, total, under = collections.Counter(), collections.defaultdict(collections.Counter), 0, collections.Counter()
for profile in data["profiles"]:
    if profile.get("type") != "evented":
        continue
    stack, before = [], 0
    for event in profile["events"]:
        spent = event["at"] - before
        before = event["at"]
        if spent > 0 and any(isPlay[frame] for frame in stack):
            real = [frame for frame in stack if not re.match(r"^(CPU_TIME|UNMANAGED_CODE_TIME|\?!\?)", names[frame])]
            leaf = short(names[real[-1]])
            total += spent
            own[leaf] += spent
            mine = [short(names[frame]) for frame in real if ours[frame]]
            callers[leaf][" < ".join(reversed(mine[-5:]))] += spent
            for name in set(mine):
                under[name] += spent
        if event["type"] == "O":
            stack.append(event["frame"])
        elif stack:
            stack.pop()

print("own time")
for name, spent in own.most_common(45):
    print(f"{100 * spent / total:6.1f}  {name[:150]}")
print("with all that it calls")
for name, spent in under.most_common(110):
    print(f"{100 * spent / total:6.1f}  {name[:150]}")
print("callers")
for name, spent in own.most_common(14):
    print(f"{100 * spent / total:6.1f}  {name[:150]}")
    for way, part in callers[name].most_common(9):
        print(f"        {100 * part / total:5.1f}  {way[:330]}")
