import csv, sys
import numpy as np
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.colors import LogNorm
from matplotlib.patches import Rectangle, Circle

src, out = sys.argv[1], sys.argv[2]
L, W = 105.0, 68.0; hl, hw = L/2, W/2
pos = {}; shots = []; goals = []
with open(src) as f:
    for row in csv.DictReader(f):
        if row['kind'] == 'pos':
            pos.setdefault((row['side'], int(row['shirt']), row['role']), []).append((float(row['x']), float(row['z']), int(row['tick'])))
        elif row['kind'] == 'shot': shots.append((float(row['x']), float(row['z']), row['side']))
        elif row['kind'] == 'goal': goals.append((float(row['x']), float(row['z']), row['side']))

def pitch(ax):
    ax.set_facecolor('#1f6b3a')
    ax.add_patch(Rectangle((-hl, -hw), L, W, fill=False, lw=2, ec='white'))
    ax.plot([0,0],[-hw,hw], color='white', lw=2)
    ax.add_patch(Circle((0,0), 9.15, fill=False, lw=2, ec='white'))
    ax.plot([0],[0], marker='o', color='white', ms=4)
    for sx in (-1, 1):
        ax.add_patch(Rectangle((sx*hl - (16.5 if sx>0 else 0), -20.16), 16.5, 40.32, fill=False, lw=2, ec='white'))
        ax.add_patch(Rectangle((sx*hl - (5.5 if sx>0 else 0), -9.16), 5.5, 18.32, fill=False, lw=2, ec='white'))
        ax.plot([sx*hl, sx*hl], [-3.66, 3.66], color='white', lw=4)
    ax.set_xlim(-hl-4, hl+4); ax.set_ylim(-hw-4, hw+4)
    ax.set_aspect('equal'); ax.set_xticks([]); ax.set_yticks([])

col = {'H': '#4da3ff', 'A': '#ff5a5a'}
fig, axes = plt.subplots(2, 2, figsize=(20, 13))
fig.patch.set_facecolor('#111')

ax = axes[0][0]; pitch(ax)
win = 30*60
for (side, shirt, role), pts in sorted(pos.items()):
    tr = [(x,z) for (x,z,t) in pts if t <= win]
    if len(tr) < 2: continue
    ax.plot([p[0] for p in tr], [p[1] for p in tr], color=col[side], lw=1.4, alpha=0.9)
    ax.plot(tr[-1][0], tr[-1][1], 'o', color=col[side], ms=5)
ax.set_title('(a) Trails - first 30 seconds, all 22 players', color='white', fontsize=14)

ax = axes[0][1]; pitch(ax)
for (side, shirt, role), pts in sorted(pos.items()):
    mx = sum(p[0] for p in pts)/len(pts); mz = sum(p[1] for p in pts)/len(pts)
    ax.plot(mx, mz, 'o', color=col[side], ms=14, mec='white', mew=1.2)
    ax.text(mx, mz, str(shirt), color='black', fontsize=8, ha='center', va='center', weight='bold')
ax.set_title('(b) Average position per player (shirt number)', color='white', fontsize=14)

for idx, side in enumerate(['H','A']):
    ax = axes[1][idx]; pitch(ax)
    xs = [x for (s,sh,r),pts in pos.items() if s==side and sh!=1 for (x,z,t) in pts]
    zs = [z for (s,sh,r),pts in pos.items() if s==side and sh!=1 for (x,z,t) in pts]
    heat, xe, ze = np.histogram2d(xs, zs, bins=[35,23], range=[[-hl,hl],[-hw,hw]])
    masked = np.ma.masked_where(heat <= 0, heat)
    mesh = ax.pcolormesh(xe, ze, masked.T, cmap='inferno',
                         norm=LogNorm(vmin=1, vmax=max(2, np.percentile(heat[heat>0], 99))),
                         alpha=0.85, shading='flat')
    mesh.set_clip_path(ax.patches[0])
    for (x,z,s) in shots:
        if s==side: ax.plot(x,z,'o',color='#8fe',ms=4,alpha=0.9)
    for (x,z,s) in goals:
        if s==side: ax.plot(x,z,'*',color='white',ms=18,mec='black')
    ax.set_title(('(c) Home' if side=='H' else '(d) Away') + ' outfield occupation, 90 minutes (circles shots, star goals)', color='white', fontsize=14)

fig.suptitle('Match position map - Home 4-3-3 (blue) vs Away 4-4-2 (red)', color='white', fontsize=18, y=0.985)
fig.text(0.5, 0.01, 'From the simulation position log: one sample per second per player. Heat maps exclude the goalkeeper and use a log colour scale.', color='#bbb', ha='center', fontsize=10)
plt.tight_layout(rect=[0,0.02,1,0.96])
plt.savefig(out, dpi=130, facecolor=fig.get_facecolor())
print('saved', out)
