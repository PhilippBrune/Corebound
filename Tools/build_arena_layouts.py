"""The fifteen arena layouts of TOWERS_AND_MAP (reworked 2026-11-22): authored here, checked, written
into Assets/ScriptableObjects/Gameplay/Waves/ArenaLayout_StageN.asset (the `_variants` block) and
drawn into Docs/Specs/DIY/img/map2_as_built_stageN.jpg.

Authoring space is the mockups': x right, y down, (0, 0) the arena's top-left corner. The assets use
the game's arena space: centred, y up. Pads and feature places are found here, not hand-placed: every
pad must stand off the lanes, inside the walls and clear of the landmark, which is easier to keep true
by rule than by hand across fifteen layouts.

Run: python Tools/build_arena_layouts.py   (needs Pillow for the preview images)
"""
import math
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
ASSETS = ROOT / 'Assets' / 'ScriptableObjects' / 'Gameplay' / 'Waves'
IMG = ROOT / 'Docs' / 'Specs' / 'DIY' / 'img'

# stage -> (size, feature kind, base lane pads, landmark tint)
STAGES = {
    1: ((16, 10), 1, 4, (0.36, 0.18, 0.11)),
    2: ((18, 11), 2, 4, (0.24, 0.20, 0.38)),
    3: ((20, 12), 3, 6, (0.33, 0.27, 0.20)),
    4: ((18, 14), 4, 6, (0.23, 0.43, 0.51)),
    5: ((23, 14), 5, 8, (0.35, 0.30, 0.16)),
}
LANE_PADS = 8
CORE_PADS = 2

# Playtest 0.2.4 (owner): "Stage 1 is too small and enemies spawn too close to the Core - Stage 1 +50 %,
# and the others bigger too". Every stage is authored as before and written 1.5x larger into the game,
# so the stages keep their order of size and every rule checked here (in authoring space) still holds.
GAME_SCALE = 1.5

# How far each feature acts in the game (StageFeatureRuntime: Forge, vents, crane, conduits; power lines
# sit on their pads). A feature is placed beside its pad only where it still reaches it after GAME_SCALE:
# the conduits stood 1.05 x 1.5 = 1.575 from their pads with a 1.5 reach and slowed nothing (2026-11-30).
FEATURE_REACH = {1: 1.6, 2: 2.6, 3: 1.6, 4: 1.5}


def L(name, name_de, outline, landmark_name, landmark, nodes, edges, gates, core, sockets):
    return dict(name=name, name_de=name_de, outline=outline, landmark_name=landmark_name, landmark=landmark,
                nodes=nodes, edges=edges, gates=gates, core=core, sockets=sockets)


LAYOUTS = {
    1: [
        L('Kiln Hall', 'Brennhalle',
          [(0, 0), (16, 0), (16, 8.5), (14.5, 10), (1.5, 10), (0, 8.5)],
          'casting pit', [(5.4, 3.2), (7.2, 2.9), (7.9, 4.3), (6.8, 5.3), (5.5, 4.9)],
          {'gW': (0, 4.6), 'f1': (3.6, 4.4), 'u1': (6.0, 1.6), 'u2': (9.0, 2.2), 'l1': (6.4, 6.6), 'l2': (9.2, 6.4),
           'gE': (16, 5.2), 'c': (11.6, 5.4)},
          [('gW', 'f1'), ('f1', 'u1'), ('u1', 'u2'), ('u2', 'c'), ('f1', 'l1'), ('l1', 'l2'), ('l2', 'c'), ('gE', 'c')],
          ['gW', 'gE'], 'c', [(('f1', 'u1'), 0.45), (('f1', 'l1'), 0.45)]),
        L('Pour Line', 'Gießstraße',
          [(0, 1.5), (1.5, 0), (14.5, 0), (16, 1.5), (16, 10), (1.5, 10), (0, 8.5)],
          'pour line', [(5.0, 4.6), (9.4, 3.9), (9.8, 4.7), (5.4, 5.4)],
          {'gN': (8, 0), 'gW': (0, 4), 'gS': (6, 10), 'f1': (3.2, 3.6), 'f2': (8.6, 7.0), 'u1': (8.6, 2.2),
           'l1': (5.2, 6.8), 'c': (12.2, 5.6)},
          [('gW', 'f1'), ('f1', 'u1'), ('gN', 'u1'), ('u1', 'c'), ('f1', 'l1'), ('gS', 'l1'), ('l1', 'f2'), ('f2', 'c')],
          ['gN', 'gW', 'gS'], 'c', [(('f1', 'l1'), 0.45), (('l1', 'f2'), 0.45)]),
        L('Crucible Ring', 'Tiegelring',
          [(1.5, 0), (14.5, 0), (16, 1.5), (16, 10), (9.6, 10), (8, 8.8), (6.4, 10), (0, 10), (0, 1.5)],
          'crucible', [(6.4, 3.4), (8.6, 3.0), (9.6, 4.6), (8.4, 6.0), (6.6, 5.6)],
          {'gN': (5, 0), 'gE': (16, 7), 'f1': (11.4, 5.2), 'u1': (9.4, 2.2), 'u2': (5.2, 2.8), 'l1': (8.4, 7.0),
           'c': (4.2, 6.8)},
          [('gN', 'u2'), ('gE', 'f1'), ('f1', 'u1'), ('u1', 'u2'), ('u2', 'c'), ('f1', 'l1'), ('l1', 'c')],
          ['gN', 'gE'], 'c', [(('f1', 'u1'), 0.45), (('f1', 'l1'), 0.45)]),
    ],
    2: [
        L('Shaft Gallery', 'Schachtgalerie',
          [(0, 0), (18, 0), (18, 9.5), (16.5, 11), (1.5, 11), (0, 9.5)],
          'reactor shaft', [(6.6, 4.2), (9.6, 4.0), (10.4, 6.0), (9.0, 7.6), (6.4, 7.0)],
          {'gW': (0, 4.2), 'gN': (6, 0), 'gE': (18, 5.6), 'f1': (4.4, 3.4), 'u1': (11.4, 3.4), 'l1': (5.0, 8.6),
           'f2': (11.8, 8.8), 'c': (13.6, 7.4)},
          [('gW', 'f1'), ('gN', 'f1'), ('f1', 'u1'), ('u1', 'c'), ('f1', 'l1'), ('l1', 'f2'), ('f2', 'c'), ('gE', 'c')],
          ['gW', 'gN', 'gE'], 'c', [(('f1', 'u1'), 0.45), (('f1', 'l1'), 0.45)]),
        L('Coolant Loop', 'Kühlschleife',
          [(0, 1.5), (1.5, 0), (18, 0), (18, 9), (16, 11), (0, 11)],
          'reactor shaft', [(8.2, 4.4), (11.2, 4.0), (12.0, 5.8), (10.6, 7.2), (8.4, 6.8)],
          {'gN': (12, 0), 'gE': (18, 4.5), 'gS': (8, 11), 'f1': (13.8, 3.0), 'u1': (7.0, 3.4), 'f2': (13.6, 8.4),
           'l1': (7.0, 8.6), 'c': (4.4, 7.6)},
          [('gN', 'f1'), ('gE', 'f1'), ('f1', 'u1'), ('u1', 'c'), ('f1', 'f2'), ('f2', 'l1'), ('l1', 'c'), ('gS', 'l1')],
          ['gN', 'gE', 'gS'], 'c', [(('f1', 'u1'), 0.45), (('f2', 'l1'), 0.5)]),
        L('Containment Hall', 'Sicherheitshalle',
          [(1.5, 0), (16.5, 0), (18, 1.5), (18, 11), (10.5, 11), (9, 9.8), (7.5, 11), (0, 11), (0, 1.5)],
          'reactor shaft', [(7.4, 3.0), (10.6, 3.0), (11.2, 4.4), (9.0, 5.2), (6.8, 4.4)],
          {'gN': (9, 0), 'gW': (0, 6.5), 'gE': (18, 6.5), 'fN': (9, 1.9), 'wA': (5.6, 2.6), 'wB': (5.0, 6.2),
           'eA': (12.4, 2.6), 'eB': (13.0, 6.2), 'c': (9, 7.0)},
          [('gN', 'fN'), ('fN', 'wA'), ('wA', 'wB'), ('wB', 'c'), ('fN', 'eA'), ('eA', 'eB'), ('eB', 'c'), ('gW', 'wB'), ('gE', 'eB')],
          ['gN', 'gW', 'gE'], 'c', [(('fN', 'wA'), 0.5), (('fN', 'eA'), 0.5)]),
    ],
    3: [
        L('Scrap Mountain', 'Schrottberg',
          [(0, 1.5), (1.5, 0), (18.5, 0), (20, 1.5), (20, 10.5), (18.5, 12), (1.5, 12), (0, 10.5)],
          'scrap mountain', [(6.6, 3.6), (11.2, 3.0), (13.0, 5.4), (11.0, 7.0), (7.0, 6.6)],
          {'gW': (0, 5), 'gN': (10, 0), 'gE': (20, 6.4), 'f1': (4.4, 5.6), 'f2': (15.0, 4.0), 'u1': (6.8, 2.0),
           'u2': (12.2, 2.1), 'm1': (5.8, 8.2), 'm2': (14.6, 8.0), 'c': (10, 9.2)},
          [('gW', 'f1'), ('f1', 'm1'), ('m1', 'c'), ('f1', 'u1'), ('gN', 'u1'), ('u1', 'u2'), ('u2', 'f2'), ('gE', 'f2'),
           ('f2', 'm2'), ('m2', 'c')],
          ['gW', 'gN', 'gE'], 'c', [(('f1', 'm1'), 0.45), (('f2', 'm2'), 0.45), (('u1', 'u2'), 0.5)]),
        L('Breaker Yard', 'Abwrackhof',
          [(0, 0), (18.5, 0), (20, 1.5), (20, 12), (1.5, 12), (0, 10.5)],
          'scrap mountain', [(5.2, 4.0), (9.4, 3.4), (11.0, 5.6), (9.0, 7.8), (5.6, 7.2)],
          {'gW': (0, 4.6), 'gS': (11, 12), 'gE': (20, 8.2), 'f1': (3.6, 4.0), 'u1': (7.4, 2.2), 'u2': (12.2, 2.6),
           'l1': (4.2, 8.6), 'l2': (10.0, 9.2), 'f2': (13.0, 7.6), 'c': (15.6, 4.4)},
          [('gW', 'f1'), ('f1', 'u1'), ('u1', 'u2'), ('u2', 'c'), ('f1', 'l1'), ('l1', 'l2'), ('l2', 'f2'), ('f2', 'c'),
           ('gS', 'l2'), ('gE', 'f2')],
          ['gW', 'gS', 'gE'], 'c', [(('f1', 'u1'), 0.45), (('f1', 'l1'), 0.45), (('l2', 'f2'), 0.5)]),
        L('Sorting Floor', 'Sortierhalle',
          [(1.5, 0), (18.5, 0), (20, 1.5), (20, 12), (11.5, 12), (10, 10.8), (8.5, 12), (0, 12), (0, 1.5)],
          'scrap mountain', [(8.0, 3.2), (12.0, 3.0), (12.8, 5.0), (10.0, 6.2), (7.2, 5.0)],
          {'gN': (10, 0), 'gW': (0, 7), 'gE': (20, 7), 'fN': (10, 1.9), 'wA': (5.8, 2.8), 'wB': (4.6, 7.4),
           'eA': (14.2, 2.8), 'eB': (15.4, 7.4), 'c': (10, 8.0)},
          [('gN', 'fN'), ('fN', 'wA'), ('wA', 'wB'), ('wB', 'c'), ('fN', 'eA'), ('eA', 'eB'), ('eB', 'c'), ('gW', 'wB'), ('gE', 'eB')],
          ['gN', 'gW', 'gE'], 'c', [(('fN', 'wA'), 0.5), (('fN', 'eA'), 0.5), (('wB', 'c'), 0.5)]),
    ],
    4: [
        L('Long Vault', 'Langes Gewölbe',
          [(0, 0), (16.5, 0), (18, 1.5), (18, 12.5), (16.5, 14), (1.5, 14), (0, 12.5)],
          'frozen column', [(5.0, 5.4), (6.8, 5.0), (7.2, 7.0), (5.4, 7.4)],
          {'gN': (8, 0), 'gW': (0, 5), 'gE': (18, 7), 'gS': (6, 14), 'f1': (4.0, 3.6), 'f2': (8.6, 4.0),
           'l1': (4.2, 9.6), 'r1': (14.0, 6.0), 'c': (10.6, 8.4)},
          [('gW', 'f1'), ('gN', 'f2'), ('f1', 'f2'), ('f1', 'l1'), ('f2', 'c'), ('gS', 'l1'), ('l1', 'c'),
           ('gE', 'r1'), ('r1', 'c'), ('f2', 'r1')],
          ['gN', 'gW', 'gE', 'gS'], 'c', [(('f1', 'f2'), 0.45), (('f1', 'l1'), 0.45), (('f2', 'r1'), 0.45)]),
        L('Ice Gallery', 'Eisgalerie',
          [(1.5, 0), (18, 0), (18, 12), (16, 14), (0, 14), (0, 1.5)],
          'frozen column', [(8.2, 6.0), (10.6, 5.6), (11.2, 7.8), (8.6, 8.2)],
          {'gN': (12, 0), 'gW': (0, 8), 'gS': (8, 14), 'gE': (18, 5), 'f1': (12.2, 3.4), 'u1': (8.0, 3.6),
           'f2': (14.4, 7.0), 'l1': (12.0, 10.4), 'l2': (6.4, 10.0), 'f3': (4.0, 7.6), 'c': (5.0, 4.4)},
          [('gN', 'f1'), ('f1', 'u1'), ('u1', 'c'), ('f1', 'f2'), ('gE', 'f2'), ('f2', 'l1'), ('l1', 'l2'), ('l2', 'f3'),
           ('f3', 'c'), ('gS', 'l2'), ('gW', 'f3')],
          ['gN', 'gW', 'gS', 'gE'], 'c', [(('f1', 'u1'), 0.5), (('f2', 'l1'), 0.5), (('l2', 'f3'), 0.5)]),
        L('Frozen Spine', 'Frostrückgrat',
          [(0, 1.5), (1.5, 0), (18, 0), (18, 14), (2, 14), (0, 12)],
          'frozen column', [(5.2, 5.2), (7.2, 4.8), (7.6, 7.6), (5.4, 8.0)],
          {'gW': (0, 5.5), 'gN': (11, 0), 'gE': (18, 9.5), 'gS': (11, 14), 'f1': (3.4, 5.2), 'u1': (5.0, 2.8),
           'f2': (11.0, 3.0), 'l1': (3.6, 9.6), 'l2': (8.6, 9.8), 'f3': (11.4, 10.6), 'c': (11.4, 6.8)},
          [('gW', 'f1'), ('f1', 'u1'), ('u1', 'f2'), ('gN', 'f2'), ('f2', 'c'), ('f1', 'l1'), ('l1', 'l2'), ('l2', 'f3'),
           ('f3', 'c'), ('gS', 'f3'), ('gE', 'f3')],
          ['gW', 'gN', 'gE', 'gS'], 'c', [(('u1', 'f2'), 0.5), (('l2', 'f3'), 0.5), (('f3', 'c'), 0.5)]),
    ],
    5: [
        L('Central Dais', 'Zentrales Podest',
          [(1.5, 0), (21.5, 0), (23, 1.5), (23, 12.5), (21.5, 14), (1.5, 14), (0, 12.5), (0, 1.5)],
          'conduit spire', [(10, 4.6), (12, 4.6), (12.6, 6.0), (11, 6.9), (9.4, 6.0)],
          {'gN': (11, 0), 'gW': (0, 7), 'gE': (23, 7), 'gS': (11, 14), 'f1': (8.0, 3.6), 'f2': (14.0, 3.6),
           'w1': (5.6, 7.4), 'e1': (16.4, 7.4), 'c': (11, 9.2)},
          [('gN', 'f1'), ('gN', 'f2'), ('f1', 'w1'), ('f2', 'e1'), ('gW', 'w1'), ('gE', 'e1'), ('w1', 'c'),
           ('e1', 'c'), ('gS', 'c'), ('f1', 'f2')],
          ['gN', 'gW', 'gE', 'gS'], 'c', [(('f1', 'w1'), 0.45), (('f2', 'e1'), 0.45), (('gN', 'f1'), 0.5)]),
        L('Nexus Cross', 'Nexuskreuz',
          [(0, 0), (23, 0), (23, 6), (21, 7), (23, 8), (23, 14), (0, 14), (0, 8), (2, 7), (0, 6)],
          'conduit spire', [(14.6, 4.0), (16.6, 4.0), (17.2, 5.4), (15.6, 6.2), (14.0, 5.4)],
          {'gW': (0, 3.5), 'gN': (6, 0), 'gS': (17, 14), 'gE': (23, 10.5), 'fW': (4.2, 4.0), 'l1': (5.0, 9.8),
           'fS': (17.4, 10.4), 'u1': (19.6, 3.6), 'u2': (13.0, 2.4), 'c': (11.5, 7.0)},
          [('gW', 'fW'), ('gN', 'fW'), ('fW', 'c'), ('fW', 'l1'), ('l1', 'c'), ('gS', 'fS'), ('gE', 'fS'), ('fS', 'c'),
           ('fS', 'u1'), ('u1', 'u2'), ('u2', 'c')],
          ['gW', 'gN', 'gS', 'gE'], 'c', [(('fW', 'c'), 0.5), (('fS', 'c'), 0.5), (('u2', 'c'), 0.5)]),
        L('Spire Ring', 'Turmring',
          [(2, 0), (21, 0), (23, 2), (23, 12), (21, 14), (2, 14), (0, 12), (0, 2)],
          'conduit spire', [(10.4, 4.6), (12.6, 4.6), (13.2, 6.2), (11.5, 7.2), (9.8, 6.2)],
          {'gN': (11.5, 0), 'gW': (0, 5), 'gE': (23, 5), 'gS': (17, 14), 'fN': (11.5, 2.6), 'wA': (7.6, 3.6),
           'wB': (6.4, 8.4), 'eA': (15.4, 3.6), 'eB': (16.6, 8.4), 'c': (11.5, 10.4)},
          [('gN', 'fN'), ('fN', 'wA'), ('wA', 'wB'), ('wB', 'c'), ('fN', 'eA'), ('eA', 'eB'), ('eB', 'c'), ('gW', 'wA'),
           ('gE', 'eA'), ('gS', 'eB')],
          ['gN', 'gW', 'gE', 'gS'], 'c', [(('fN', 'wA'), 0.5), (('fN', 'eA'), 0.5), (('eB', 'c'), 0.5)]),
    ],
}


# ---- geometry ----------------------------------------------------------------------------------

def inside(poly, p):
    x, y = p
    result = False
    j = len(poly) - 1
    for i in range(len(poly)):
        xi, yi = poly[i]
        xj, yj = poly[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            result = not result
        j = i
    return result


def seg_dist(p, a, b):
    ax, ay = a
    bx, by = b
    px, py = p
    dx, dy = bx - ax, by - ay
    length2 = dx * dx + dy * dy
    t = 0 if length2 == 0 else max(0, min(1, ((px - ax) * dx + (py - ay) * dy) / length2))
    cx, cy = ax + t * dx, ay + t * dy
    return math.hypot(px - cx, py - cy)


def poly_edge_dist(poly, p):
    return min(seg_dist(p, poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly)))


def lane_dist(layout, p):
    nodes = layout['nodes']
    return min(seg_dist(p, nodes[a], nodes[b]) for a, b in layout['edges'])


def shortest_path(layout, start, goal, closed=()):
    nodes, edges = layout['nodes'], layout['edges']
    dist = {start: 0}
    prev = {}
    todo = set(nodes)
    while todo:
        current = min((n for n in todo if n in dist), key=lambda n: dist[n], default=None)
        if current is None or current == goal:
            break
        todo.remove(current)
        for index, (a, b) in enumerate(edges):
            if index in closed:
                continue
            other = b if a == current else a if b == current else None
            if other is None or other not in todo:
                continue
            d = dist[current] + math.dist(nodes[current], nodes[other])
            if d < dist.get(other, 1e9):
                dist[other] = d
                prev[other] = current
    if goal not in dist:
        return None
    path = [goal]
    while path[-1] != start:
        path.append(prev[path[-1]])
    return list(reversed(path))


# ---- automatic pads and feature places ---------------------------------------------------------

def place_pads(layout, size):
    outline, landmark, nodes = layout['outline'], layout['landmark'], layout['nodes']
    core = nodes[layout['core']]
    blocked = [nodes[g] for g in layout['gates']] + [core]
    for (a, b), t in layout['sockets']:
        pa, pb = nodes[a], nodes[b]
        blocked.append((pa[0] + (pb[0] - pa[0]) * t, pa[1] + (pb[1] - pa[1]) * t))
    candidates = []
    y = 0.5
    while y < size[1]:
        x = 0.5
        while x < size[0]:
            p = (x, y)
            if inside(outline, p) and poly_edge_dist(outline, p) >= 0.95 and not inside(landmark, p) \
                    and poly_edge_dist(landmark, p) >= 0.95 and lane_dist(layout, p) >= 1.05:
                candidates.append(p)
            x += 0.25
        y += 0.25

    def far_from(p, others, gap):
        return all(math.dist(p, o) >= gap for o in others)

    core_pads = []
    for p in sorted(candidates, key=lambda q: abs(math.dist(q, core) - 1.8)):
        if 1.4 <= math.dist(p, core) <= 2.6 and far_from(p, core_pads + blocked[:-1], 2.0):
            core_pads.append(p)
            if len(core_pads) == CORE_PADS:
                break
    forks = [nodes[n] for n in nodes if n.startswith(('f', 'u', 'l', 'w', 'e', 'm', 'r'))]
    # The smallest arenas need the pads a little closer: the gap shrinks until eight fit.
    for gap in (1.6, 1.45, 1.3):
        lane_pads = pick_lane_pads(layout, candidates, core_pads, blocked, forks, gap)
        if len(lane_pads) == LANE_PADS:
            break
    else:
        raise SystemExit('%s: only %d lane pads fit' % (layout['name'], len(lane_pads)))
    layout['core_pads'] = core_pads
    layout['pads'] = lane_pads


def pick_lane_pads(layout, candidates, core_pads, blocked, forks, gap):
    def far_from(p, others, min_gap):
        return all(math.dist(p, o) >= min_gap for o in others)

    lane_pads = []
    while len(lane_pads) < LANE_PADS:
        taken = lane_pads + core_pads + blocked
        best, best_score = None, -1e9
        for p in candidates:
            near_lane = lane_dist(layout, p)
            if near_lane > 2.8 or not far_from(p, taken, gap):
                continue
            spread = min(math.dist(p, q) for q in taken)
            near_fork = min(math.dist(p, f) for f in forks) if forks else 5
            score = min(spread, 4.5) * 1.0 - near_fork * 0.35 - abs(near_lane - 1.5) * 0.8
            if score > best_score:
                best, best_score = p, score
        if best is None:
            break
        lane_pads.append(best)
    return lane_pads


def place_feature(layout, kind):
    nodes, core = layout['nodes'], layout['nodes'][layout['core']]
    outline, landmark = layout['outline'], layout['landmark']
    pads, core_pads = layout['pads'], layout['core_pads']
    others = [nodes[g] for g in layout['gates']] + [core]

    # A spot on a ring around the pad: inside the walls, off the lanes and the landmark, clear of
    # every other pad - preferring the side away from the Core, then going round.
    def beside(pad, used):
        away = math.atan2(pad[1] - core[1], pad[0] - core[0])
        for radius in (r for r in (1.05, 1.25, 0.9, 0.8) if r * GAME_SCALE <= FEATURE_REACH.get(kind, 9)):
            for step in range(16):
                angle = away + (step + 1) // 2 * (1 if step % 2 else -1) * math.pi / 8
                p = (pad[0] + math.cos(angle) * radius, pad[1] + math.sin(angle) * radius)
                if inside(outline, p) and poly_edge_dist(outline, p) >= 0.6 and not inside(landmark, p)                         and poly_edge_dist(landmark, p) >= 0.5 and lane_dist(layout, p) >= 0.85                         and all(math.dist(p, q) >= 0.95 for q in pads + core_pads if q != pad)                         and all(math.dist(p, q) >= 1.2 for q in others + used):
                    return (round(p[0], 2), round(p[1], 2))
        raise SystemExit('%s: no room for the feature beside %s' % (layout['name'], pad))

    if kind == 1:      # Forge: beside the first Core pad
        layout['feature'] = [beside(core_pads[0], [])]
    elif kind == 2:    # Reactor vents: beside two lane pads
        first = beside(pads[0], [])
        layout['feature'] = [first, beside(pads[2], [first])]
    elif kind == 3:    # Magnet crane: beside the second Core pad
        layout['feature'] = [beside(core_pads[1], [])]
    elif kind == 4:    # Frost conduits: beside two lane pads
        first = beside(pads[0], [])
        layout['feature'] = [first, beside(pads[1], [first])]
    else:              # Power lines: the four lane pads they link
        layout['feature'] = [tuple(p) for p in pads[:4]]


# ---- checks ------------------------------------------------------------------------------------

# Playtest 2026-12-09 (D2): the arena's border is never out of reach. The outline runs along each side
# of the arena rectangle for at least SIDE_CONTACT of it, and what it leaves out (corner chamfers, wall
# bumps) is a small pocket the game fills with solid wall mass, never a strip that looks like floor.
SIDE_CONTACT = 0.5
POCKET_MAX = 2.5   # authoring units squared, 5.6 m2 in the game
POCKET_STEP = 0.1


def border_problems(outline, size):
    w, h = size
    problems = []
    if any(not (0 <= x <= w and 0 <= y <= h) for x, y in outline):
        problems.append('outline leaves the arena rectangle')
    sides = (('west', 0, 0, h), ('east', 0, w, h), ('north', 1, 0, w), ('south', 1, h, w))
    for name, axis, at, span in sides:
        contact = sum(math.dist(a, b) for a, b in zip(outline, outline[1:] + outline[:1]) if a[axis] == at == b[axis])
        if contact < SIDE_CONTACT * span:
            problems.append('outline runs along only %.1f of the %s border (%.1f)' % (contact, name, span))
    cols, rows = round(w / POCKET_STEP), round(h / POCKET_STEP)
    outside = {(i, j) for i in range(cols) for j in range(rows)
               if not inside(outline, ((i + 0.5) * POCKET_STEP, (j + 0.5) * POCKET_STEP))}
    while outside:
        first = outside.pop()
        stack, cells = [first], 0
        while stack:
            i, j = stack.pop()
            cells += 1
            for n in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)):
                if n in outside:
                    outside.remove(n)
                    stack.append(n)
        if cells * POCKET_STEP ** 2 > POCKET_MAX:
            problems.append('%.1f units of dead floor outside the walls near (%.1f, %.1f)' % (
                cells * POCKET_STEP ** 2, first[0] * POCKET_STEP, first[1] * POCKET_STEP))
    return problems


def check(layout, stage):
    problems = []
    nodes, outline, landmark = layout['nodes'], layout['outline'], layout['landmark']
    gate_set = set(layout['gates'])
    for index, (a, b) in enumerate(layout['edges']):
        for step in range(1, 20):
            t = step / 20
            p = (nodes[a][0] + (nodes[b][0] - nodes[a][0]) * t, nodes[a][1] + (nodes[b][1] - nodes[a][1]) * t)
            near_gate = (a in gate_set and t < 0.3) or (b in gate_set and t > 0.7)
            if not inside(outline, p) and not near_gate:
                problems.append('lane %s-%s leaves the walls' % (a, b))
                break
            if inside(landmark, p) or poly_edge_dist(landmark, p) < 0.45:
                problems.append('lane %s-%s touches the landmark' % (a, b))
                break
    for gate in layout['gates']:
        if shortest_path(layout, gate, layout['core']) is None:
            problems.append('gate %s cannot reach the Core' % gate)
    edge_index = {frozenset(e): i for i, e in enumerate(layout['edges'])}
    for (a, b), _ in layout['sockets']:
        closed = {edge_index[frozenset((a, b))]}
        if any(shortest_path(layout, g, layout['core'], closed) is None for g in layout['gates']):
            problems.append('socket %s-%s alone cuts a gate off' % (a, b))
    for p in layout['pads'] + layout['core_pads']:
        if not inside(outline, p) or inside(landmark, p) or lane_dist(layout, p) < 1.0:
            problems.append('pad %s misplaced' % (p,))
    problems += border_problems(outline, STAGES[stage][0])
    if problems:
        raise SystemExit('Stage %d %s:\n  ' % (stage, layout['name']) + '\n  '.join(problems))


# ---- YAML --------------------------------------------------------------------------------------

def to_game(p, size):
    return (round((p[0] - size[0] / 2) * GAME_SCALE, 3), round((size[1] / 2 - p[1]) * GAME_SCALE, 3))


def vec_list(points, size, indent):
    if not points:
        return ' []\n'
    return '\n' + ''.join('%s- {x: %s, y: %s}\n' % (indent, *to_game(p, size)) for p in points)


def variant_yaml(layout, size, base, tint):
    keys = list(layout['nodes'].keys())
    index = {k: i for i, k in enumerate(keys)}
    edge_index = {frozenset(e): i for i, e in enumerate(layout['edges'])}
    out = '  - _name: %s\n' % layout['name']
    out += '    _nameDe: %s\n' % layout['name_de']
    out += '    _outline:' + vec_list(layout['outline'], size, '    ')
    out += '    _landmarkName: %s\n' % layout['landmark_name']
    out += '    _landmark:' + vec_list(layout['landmark'], size, '    ')
    out += '    _landmarkTint: {r: %s, g: %s, b: %s, a: 1}\n' % tint
    out += '    _nodes:' + vec_list([layout['nodes'][k] for k in keys], size, '    ')
    out += '    _edges:\n' + ''.join('    - {x: %d, y: %d}\n' % (index[a], index[b]) for a, b in layout['edges'])
    out += '    _gateNodes:\n' + ''.join('    - %d\n' % index[g] for g in layout['gates'])
    out += '    _coreNode: %d\n' % index[layout['core']]
    out += '    _socketEdges:\n' + ''.join('    - %d\n' % edge_index[frozenset(e)] for e, _ in layout['sockets'])
    out += '    _socketAlong:\n' + ''.join('    - %s\n' % t for _, t in layout['sockets'])
    out += '    _pads:' + vec_list(layout['pads'], size, '    ')
    out += '    _basePadCount: %d\n' % base
    out += '    _corePads:' + vec_list(layout['core_pads'], size, '    ')
    out += '    _featurePositions:' + vec_list(layout['feature'], size, '    ')
    return out


def write_asset(stage, layouts):
    size, kind, base, tint = STAGES[stage]
    path = ASSETS / ('ArenaLayout_Stage%d.asset' % stage)
    text = path.read_text(encoding='utf-8')
    text = re.sub(r'\n  _featureKind: .*', '', text)
    text = re.sub(r'\n  _variants:(\n    .*|\n  - .*)*', '', text)
    text = re.sub(r'_arenaSize: \{x: [-\d.]+, y: [-\d.]+\}', '_arenaSize: {x: %g, y: %g}' % (size[0] * GAME_SCALE, size[1] * GAME_SCALE), text)
    text = text.rstrip('\n') + '\n  _featureKind: %d\n  _variants:\n' % kind
    text += ''.join(variant_yaml(l, size, base, tint) for l in layouts)
    path.write_text(text, encoding='utf-8', newline='\n')


# ---- preview -----------------------------------------------------------------------------------

def preview(stage, layouts):
    try:
        from PIL import Image, ImageDraw, ImageFont
    except ImportError:
        print('  (no Pillow - preview skipped)')
        return
    size = STAGES[stage][0]
    width = 620
    unit = (width - 40) / size[0]
    height = int(70 + size[1] * unit + 20)
    sheet = Image.new('RGB', (width * 3 + 40, height + 70), (13, 16, 23))
    draw = ImageDraw.Draw(sheet)
    font = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', 26)
    small = ImageFont.truetype('C:/Windows/Fonts/arial.ttf', 16)
    draw.text((20, 18), 'Stage %d - the three layouts as built (Tools/build_arena_layouts.py)' % stage, font=font, fill=(240, 237, 230))
    for column, layout in enumerate(layouts):
        ox, oy = 10 + column * (width + 10), 60

        def px(p):
            return (ox + 20 + p[0] * unit, oy + 60 + p[1] * unit)

        d = ImageDraw.Draw(sheet, 'RGBA')
        # Outside the outline is solid wall mass, as in the game (StageArenaArtPresenter.CreateOutsideMass).
        d.rectangle([ox + 20, oy + 60, ox + 20 + size[0] * unit, oy + 60 + size[1] * unit], fill=(6, 7, 10), outline=(90, 100, 120))
        d.polygon([px(p) for p in layout['outline']], fill=(44, 52, 68), outline=(150, 165, 190))
        d.polygon([px(p) for p in layout['landmark']], fill=tuple(int(c * 255) for c in STAGES[stage][3]) + (255,))
        nodes = layout['nodes']
        for a, b in layout['edges']:
            d.line([px(nodes[a]), px(nodes[b])], fill=(255, 140, 60, 220), width=4)
        for (a, b), t in layout['sockets']:
            pa, pb = nodes[a], nodes[b]
            c = px((pa[0] + (pb[0] - pa[0]) * t, pa[1] + (pb[1] - pa[1]) * t))
            d.ellipse([c[0] - 6, c[1] - 6, c[0] + 6, c[1] + 6], outline=(90, 220, 255), width=3)
        for p in layout['pads']:
            c = px(p)
            d.regular_polygon((c[0], c[1], unit * 0.3), 6, fill=(90, 220, 255, 70), outline=(90, 220, 255))
        for p in layout['core_pads']:
            c = px(p)
            d.regular_polygon((c[0], c[1], unit * 0.3), 6, fill=(255, 199, 89, 70), outline=(255, 199, 89))
        for p in layout['feature']:
            c = px(p)
            d.ellipse([c[0] - 7, c[1] - 7, c[0] + 7, c[1] + 7], fill=(255, 110, 40))
        c = px(nodes[layout['core']])
        d.polygon([(c[0], c[1] - 14), (c[0] + 9, c[1]), (c[0], c[1] + 14), (c[0] - 9, c[1])], fill=(255, 199, 89))
        for g in layout['gates']:
            c = px(nodes[g])
            d.rectangle([c[0] - 10, c[1] - 10, c[0] + 10, c[1] + 10], outline=(255, 140, 60), width=3)
        d.text((ox + 20, oy + 10), '%s / %s' % (layout['name'], layout['name_de']), font=font, fill=(255, 199, 89))
        d.text((ox + 20, oy + 40), '%d gates, %d sockets, pads %d+%d (first %d open)' % (
            len(layout['gates']), len(layout['sockets']), len(layout['pads']), len(layout['core_pads']), STAGES[stage][2]),
            font=small, fill=(170, 180, 198))
    sheet.save(IMG / ('map2_as_built_stage%d.jpg' % stage), quality=88)


def main():
    # The border rule itself: a full rectangle passes, the pre-0.3.1 one-unit inset does not.
    assert not border_problems([(0, 0), (4, 0), (4, 4), (0, 4)], (4, 4))
    assert len(border_problems([(1, 1), (5, 1), (5, 5), (1, 5)], (6, 6))) == 5
    for stage, layouts in LAYOUTS.items():
        size, kind, base, tint = STAGES[stage]
        for layout in layouts:
            place_pads(layout, size)
            place_feature(layout, kind)
            check(layout, stage)
        write_asset(stage, layouts)
        preview(stage, layouts)
        print('stage %d: %d layouts written' % (stage, len(layouts)))


if __name__ == '__main__':
    main()
