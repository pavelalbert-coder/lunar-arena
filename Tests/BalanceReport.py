"""Summarize the paired duel test without external dependencies."""
import csv
from collections import Counter, defaultdict
from pathlib import Path
from statistics import median

from source_check import project_version

root = Path(__file__).resolve().parents[1]
version = project_version((root / "LunarArena/ProjectSettings/ProjectSettings.asset").read_text(encoding="utf-8-sig"))
base = root / "outputs" / f"Balance-{version}.csv"
pairs = defaultdict(list)
totals = defaultdict(Counter)
with base.with_suffix(".csv").open(encoding="utf-8-sig") as src:
    for row in csv.DictReader(src):
        pairs[row["modelA"], row["modelB"]].append(row)

assert len(pairs) == 15
tables = {False: "", True: ""}
all_games = Counter()
for (a, b), games in pairs.items():
    c = Counter(x["winner"] for x in games)
    assert len(games) == 1000 and set(c) <= {"A", "B", "draw", "timeout"}
    assert Counter(x["left"] for x in games) == {"A": 500, "B": 500}
    all_games.update(c)
    if a != b:
        assert sorted(x["seed"] for x in games if x["left"] == "A") == sorted(
            x["seed"] for x in games if x["left"] == "B")
        for model, side in [(a, "A"), (b, "B")]:
            totals[model].update(wins=c[side], draws=c["draw"], limits=c["timeout"])
    duration = median(int(x["ticks60"]) for x in games) / 60
    tables[a == b] += (f'<tr><th>{a} / {b}</th><td>{c["A"]}</td><td>{c["B"]}</td>'
                       f'<td>{c["draw"]}</td><td>{c["timeout"]}</td>'
                       f'<td>{duration:.1f} s</td></tr>')

print(all_games, dict(totals))
html = """<!doctype html><html lang="en"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Lunar Arena • Tank benchmark @VERSION@</title>
<style>
body{background:#07101d;color:#eef6ff;font:16px/1.5 system-ui;margin:4% auto;max-width:920px;padding:0 4%}
b,h2{color:#54e2ff}h1{font-size:clamp(28px,5vw,46px);margin:8px 0}
p{color:#bccedf}strong{color:#ffc361}div{overflow:auto}table{width:100%;border-collapse:collapse}
th,td{text-align:right;border-bottom:1px solid #243b52;padding:9px;font-variant-numeric:tabular-nums;white-space:nowrap}
th:first-child{text-align:left}thead{color:#9cb7ce}tr:hover{background:#112a40}
article{display:grid;grid-template-columns:78px 1fr 78px;align-items:center;margin:10px 0}
i{background:#13293c}span{display:block;background:#50d9f6;height:11px}strong{text-align:right}
</style><b>LUNAR ARENA　 /　 @VERSION@</b><h1>15,000 tank duels</h1>
<p>Two bots on Sergeant difficulty with the Balanced personality use standard physics on a small map. Each pair of different models switches sides on each of 500 maps.</p>
<h2>Wins against other models</h2>
<p>Each tank plays 4,000 duels. Draws and timeouts count toward the total. These results describe bot performance.</p>"""
html = html.replace("@VERSION@", version)
for model, c in sorted(totals.items(), key=lambda pair: -pair[1]["wins"]):
    pct = c["wins"] / 40
    html += (f'<article>{model}<i><span style="width:{pct}%"></span></i>'
             f'<strong>{pct:.2f} %</strong></article>')
for same, title in [(False, "Cross-model duels"), (True, "Same-model controls")]:
    html += f"<h2>{title}</h2>"
    if same:
        html += "<p>A and B pilot identical models. Each starts 500 times on each side across 1,000 different map seeds.</p>"
    html += """<div><table><thead><tr><th>A / B</th><th>A wins</th><th>B wins</th>
    <th>Draws</th><th>Timeout</th><th>Median duration</th></tr></thead><tbody>""" + tables[same] + "</tbody></table></div>"
html += "<p>The 180-second timeout applies only to this test. Durations use simulation time and include timeouts.</p></html>"
base.with_suffix(".html").write_text(html, encoding="utf-8")
