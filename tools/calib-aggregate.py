import sys, statistics as st
path = sys.argv[1] if len(sys.argv) > 1 else '/tmp/calib.csv'
rows = []
for line in open(path):
    p = line.strip().split(',')
    if len(p) < 11: continue
    rows.append(dict(seed=int(p[0]), hg=int(p[1]), ag=int(p[2]), shots=int(p[3]), passes=int(p[4]),
                     comp=int(p[5]), tackles=int(p[6]), fouls=int(p[7]), cards=int(p[8]), inter=int(p[9]), poss=int(p[10])))
n = len(rows)
if not n:
    print('no rows'); sys.exit()
def avg(k): return sum(r[k] for r in rows) / n
goals = [r['hg'] + r['ag'] for r in rows]
print(f"matches={n} goals={sum(goals)/n:.2f} (min {min(goals)}, max {max(goals)}, 0-0 {sum(1 for g in goals if g==0)})"
      f" shots={avg('shots'):.1f} passes={avg('passes'):.0f} accuracy={100*avg('comp')/max(1,avg('passes')):.1f}%"
      f" poss={avg('poss'):.0f} tackles={avg('tackles'):.0f} inter={avg('inter'):.0f} fouls={avg('fouls'):.0f} cards={avg('cards'):.1f}")
