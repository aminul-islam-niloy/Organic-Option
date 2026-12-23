"""Statistics of docs/TASK_TRACKER.md: how much is done, what is still open.

    python scripts/tracker_status.py                    numbers + list of open rows
    python scripts/tracker_status.py --short            numbers only
    python scripts/tracker_status.py --area rq          open rows of one area (be, fe, oi, rq, ops …)
    python scripts/tracker_status.py --status todo      only todo | progress | untested | deferred
    python scripts/tracker_status.py --priority P1      only this priority
    python scripts/tracker_status.py --md | --json      as a Markdown table or JSON (for other tools)

Reads every table that has the columns ID and Status; no packages needed. Exit code 1 when a row cannot be read or an
ID is there twice, so a typing mistake in the tracker is noticed.
"""
import argparse, collections, json, pathlib, re, sys

TRACKER = pathlib.Path(__file__).resolve().parent.parent / "docs" / "TASK_TRACKER.md"
STATUS = {"✅": "done", "🧪": "untested", "🔄": "progress", "⬜": "todo", "⏸": "deferred"}
TITLE = {"done": "Done", "untested": "Built, not checked live", "progress": "In progress", "todo": "To do", "deferred": "Deferred"}
OPEN = ("progress", "todo", "untested", "deferred")
AREA = {"BE": "Backend", "FE": "Frontend", "OI": "Owner instructions", "RQ": "New features (RQ)", "OPS": "Operations", "DB": "Database",
        "SEC": "Security", "INT": "Integration", "KC": "Keycloak", "DOC": "Documents", "DOCS": "Documents",
        "PERF": "Performance"}
ROW_ID = re.compile(r"^\**([A-Z]{2,5})-(\d+[A-Za-z]*)\**$")


def cells(line):
    """Cells of a table row; a | inside `code` or written as \\| does not end a cell."""
    out, cell, code, previous = [], "", False, ""
    for ch in line.strip().removeprefix("|").removesuffix("|"):
        if ch == "`":
            code = not code
        if ch == "|" and not code and previous != "\\":
            out.append(cell.strip()); cell = ""
        else:
            cell += ch
        previous = ch
    return out + [cell.strip()]


def read(path):
    rows, mistakes, section, head = [], [], "", None
    for number, line in enumerate(path.read_text(encoding="utf-8-sig").splitlines(), 1):
        if line.startswith("#"):
            section, head = line.lstrip("# ").strip(), None
        if not line.startswith("|"):
            if line.strip():
                head = None
            continue
        row = cells(line)
        if row[0] == "ID":
            head = row if "Status" in row else None
            continue
        if head is None or not (match := ROW_ID.match(row[0])):
            continue
        # A stray | in the text would move the columns: take the first cell that is only a status mark.
        mark = next((c[:1] for c in row[1:] if c.replace("\ufe0f", "") in STATUS), None)
        if mark is None:
            mistakes.append(f"line {number}: {row[0]} has no status")
            continue
        priority = next((c for c in row[1:] if re.fullmatch(r"P\d(/P\d)?", c)), "P?")
        text = re.sub(r"[*`]", "", row[1])
        rows.append({"id": match[0].strip("*"), "area": match[1], "status": STATUS[mark], "priority": priority[:2],
                     "text": text, "notes": re.sub(r"[*`]", "", row[-1]), "section": section, "line": number})
    for name, count in collections.Counter(r["id"] for r in rows).items():
        if count > 1:
            mistakes.append(f"{name} is there {count} times (lines {', '.join(str(r['line']) for r in rows if r['id'] == name)})")
    return rows, mistakes


def table(rows, key, names):
    """One line per value of `key`: number of rows by status, share built (done + untested) and share checked live."""
    counts = collections.defaultdict(collections.Counter)
    for r in rows:
        counts[r[key]][r["status"]] += 1
    lines = []
    for value in sorted(counts, key=lambda v: (-sum(counts[v].values()), v) if key == "area" else v):
        lines.append(line_of(names.get(value, value), counts[value]))
    return lines + [line_of("Total", collections.Counter(r["status"] for r in rows))]


def line_of(name, c):
    planned = sum(c.values()) - c["deferred"]
    share = lambda n: f"{round(100 * n / planned)} %" if planned else "-"
    return [name, sum(c.values()), c["done"], c["untested"], c["progress"], c["todo"], c["deferred"], share(c["done"] + c["untested"]), share(c["done"])]


HEAD = ["", "Rows", "Done", "Untested", "Progress", "To do", "Deferred", "Built", "Live"]


def show(lines, markdown):
    if markdown:
        print("| " + " | ".join(HEAD) + " |\n|" + "---|" * len(HEAD))
        for l in lines:
            print("| " + " | ".join(map(str, l)) + " |")
    else:
        width = max(len(str(l[0])) for l in lines) + 2
        print(" " * width + "".join(f"{h:>10}" for h in HEAD[1:]))
        for l in lines:
            print(f"{l[0]:<{width}}" + "".join(f"{str(v):>10}" for v in l[1:]))
    print()


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    p = argparse.ArgumentParser(description="Statistics of docs/TASK_TRACKER.md")
    p.add_argument("--area"); p.add_argument("--priority"); p.add_argument("--status", choices=OPEN)
    p.add_argument("--short", action="store_true"); p.add_argument("--md", action="store_true"); p.add_argument("--json", action="store_true")
    p.add_argument("--file", type=pathlib.Path, default=TRACKER)
    a = p.parse_args()

    rows, mistakes = read(a.file)
    if a.area: rows = [r for r in rows if r["area"] == a.area.upper()]
    if a.priority: rows = [r for r in rows if r["priority"] == a.priority.upper()]
    open_rows = [r for r in rows if r["status"] != "done" and a.status in (None, r["status"])]
    if a.json:
        print(json.dumps({"counts": collections.Counter(r["status"] for r in rows), "open": open_rows, "mistakes": mistakes}, ensure_ascii=False, indent=2))
        return 1 if mistakes else 0

    show(table(rows, "area", AREA), a.md)
    show(table(rows, "priority", {}), a.md)
    if not a.short:
        for status in OPEN:
            part = sorted((r for r in open_rows if r["status"] == status), key=lambda r: (r["priority"], r["line"]))
            if not part: continue
            print(f"{'### ' if a.md else ''}{TITLE[status]} ({len(part)})\n" if a.md else f"{TITLE[status]} ({len(part)})")
            for r in part:
                text = r["text"] if len(r["text"]) <= 110 else r["text"][:107].rstrip() + "…"
                print(f"- **{r['id']}** {r['priority']} {text}" if a.md else f"  {r['id']:<9}{r['priority']}  {text}")
            print()
    for m in mistakes:
        print("CHECK THE TRACKER:", m)
    return 1 if mistakes else 0


if __name__ == "__main__":
    sys.exit(main())
