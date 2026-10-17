# -*- coding: utf-8 -*-
"""
GasISO — موتور مرجع سایزبندی لوله گاز
Reference implementation / executable spec for the C# engine.

Algorithm (extracted from the training videos of تأسیسات مهر and
validated against both worked examples — see test_sizing.py):

  1. L = the longest run, from the علمک inlet to the farthest outlet, in
          metres. ONE row is chosen from L and that SAME row sizes EVERY
          segment of the network — the method shown in the videos.

          HISTORY — do not flip this again. Between 1405/06/08 and
          1405/06/10 the app sized each segment by its OWN length, on the
          strength of a worked example the user supplied in
          Guide/نظرات.pdf (a 150 cm branch carrying 6 m3/h coming out
          3/4"). The user later reported that example was WRONG — that
          branch must be 1" — so the longest-run method was restored.

          Safety note: longest-run gives sizes >= the per-segment method,
          i.e. it errs on the safe side.
  2. Row = first table row whose lengthM >= L.
  3. Q   = for each pipe segment, the cumulative sum of the demand of ALL
          downstream consumers (no diversity factor).
  4. Size= first column (ascending) whose capacity >= Q.
  5. Collector: Q = per-unit demand * number of units.
  6. Hard constraint: from علمک R to کنتور, never below 1".
  7. A pipe is left UNSIZED (no size, drawn as a grey dashed line) when it
          cannot be trusted, rather than being given the smallest size:
            a) it is not reachable from the علمک inlet, or
            b) it closes a cycle.

          Both cases share one failure mode. The cumulative-demand walk assumes
          the network is a tree and uses a `visited` set, so such a pipe keeps
          Q = 0, picks the smallest column, and prints as a confident black
          1/2" on a stamped A3 drawing. A wrong number that looks right is the
          worst outcome for this program, so these pipes get no number at all
          and the status bar says why.

          Implementation note for the C# side: the cycle set is computed FIRST
          (union-find) and those pipes are excluded from the traversal, so the
          spanning tree the walk uses is exactly the one the unsized set is
          derived from. Cutting the loop "wherever the traversal happened to
          reach" instead would leave a DIFFERENT pipe without load than the one
          left unsized — reintroducing the phantom 1/2" on another pipe.
"""
import json, os, io

DATA = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'data')


def _load(name):
    with io.open(os.path.join(DATA, name), encoding='utf-8') as f:
        return json.load(f)


class SizingEngine:
    def __init__(self):
        self.sizes = _load('pipe-sizes.json')['sizes']          # ascending by 'order'
        self.table = _load('capacity-table.json')
        self.consumers = {c['code']: c for c in _load('consumers.json')['items']}
        self._rows = sorted(self.table['rows'], key=lambda r: r['lengthM'])

    # --- step 2: pick the table row -------------------------------------
    def select_row(self, length_m):
        for row in self._rows:
            if row['lengthM'] >= length_m:
                return row
        raise ValueError(
            'طول %.2f متر از بیشترین مقدار جدول (%d متر) بیشتر است'
            % (length_m, self._rows[-1]['lengthM']))

    # --- step 4: pick the smallest adequate size ------------------------
    def select_size(self, length_m, q, min_inch=None):
        row = self.select_row(length_m)
        for s in self.sizes:
            if min_inch is not None and s['inch'] < min_inch:
                continue
            if row['capacity'][s['key']] >= q:
                return s['key']
        raise ValueError(
            'هیچ سایزی برای Q=%s در طول %s متر کفایت نمی‌کند' % (q, length_m))

    # --- helpers ---------------------------------------------------------
    def demand(self, code, count=1):
        """Demand (m3/h) of `count` units of consumer `code`."""
        return self.consumers[code]['demand'] * count

    def total_demand(self, items):
        """items: iterable of (code, count) — cumulative downstream load."""
        return round(sum(self.demand(c, n) for c, n in items), 10)

    def run_length_m(self, segments_cm):
        """L from the summed path segments (cm -> m)."""
        return sum(segments_cm) / 100.0

    def color_of(self, size_key):
        for s in self.sizes:
            if s['key'] == size_key:
                return s['color']
        raise KeyError(size_key)

    # --- rule 6 -----------------------------------------------------------
    def size_service_line(self, length_m, q):
        """علمک R تا کنتور — never below 1 inch."""
        return self.select_size(length_m, q, min_inch=1.0)
