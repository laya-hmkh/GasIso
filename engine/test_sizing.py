# -*- coding: utf-8 -*-
"""
تست‌های پذیرش موتور سایزبندی
Ground truth = the two fully worked examples in the training videos.
If these pass, the algorithm AND the capacity table are both correct.
"""
from __future__ import print_function
import sys, io
from gas_sizing import SizingEngine

if sys.stdout.encoding and sys.stdout.encoding.lower() != 'utf-8':
    sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8')

E = SizingEngine()
passed = failed = 0


def check(label, got, want):
    global passed, failed
    ok = got == want
    if ok:
        passed += 1
    else:
        failed += 1
    print(u'  [%s] %-34s got=%-8s want=%-8s' % (u'PASS' if ok else u'FAIL', label, got, want))


# ==== VIDEO 1 =========================================================
# L = 180+36+39+60+195+20+25+95+192+50+370+870+65+1980+25+56+150+465 = 5580 cm
print(u'\n=== Video 1 (bwu5o17) — کلکتور ۶ واحد ===')
# video shows: ...=4873+465+187+55=5580 cm  (first group sums to 4873)
segs1 = [180, 36, 39, 60, 195, 20, 25, 95, 192, 50, 370, 870, 65, 1980, 25, 56, 150, 465]
check(u'L group-1 (cm)', sum(segs1), 4873)
segs1 += [465, 187, 55]
L1 = E.run_length_m(segs1)
check(u'L (cm sum)', sum(segs1), 5580)
check(u'L (m)', L1, 55.8)
check(u'table row', E.select_row(L1)['lengthM'], 60)

# per-unit = اجاق گاز فردار 0.7 + پکیج 3.5 = 4.2
q_unit = E.total_demand([('GC', 1), ('PK/RCT', 1)])
check(u'Q per unit', q_unit, 4.2)

check(u'کلکتور  Q=25.2', E.select_size(L1, q_unit * 6), u'2 1/2"')
check(u'لوله اصلی Q=4.2', E.select_size(L1, 4.2), u'1 1/4"')
check(u'اجاق     Q=0.7', E.select_size(L1, 0.7), u'1/2"')
check(u'پکیج     Q=3.5', E.select_size(L1, 3.5), u'1"')

# ==== VIDEO 2 =========================================================
# L = 35+110+135+95+20+25+90+72+1070+40+70+90 +295+146+70+75+230+175 = 2843 cm
print(u'\n=== Video 2 (kwcq859) — کلکتور ۵ واحد ===')
segs2 = [35, 110, 135, 95, 20, 25, 90, 72, 1070, 40, 70, 90,
         295, 146, 70, 75, 230, 175]
L2 = E.run_length_m(segs2)
check(u'L (cm sum)', sum(segs2), 2843)
check(u'L (m)', L2, 28.43)
check(u'table row', E.select_row(L2)['lengthM'], 30)

# per-unit 3.4 = اجاق 0.7 + بخاری 0.6 + بخاری 0.6 + آبگرمکن زمینی 1.5
q_unit2 = E.total_demand([('GC', 1), ('H', 2), ('GWH', 1)])
check(u'Q per unit', q_unit2, 3.4)

check(u'کلکتور   Q=17.0', E.select_size(L2, q_unit2 * 5), u'2"')
check(u'لوله اصلی Q=3.4', E.select_size(L2, 3.4), u'1"')
check(u'آبگرمکن  Q=2.2', E.select_size(L2, 2.2), u'3/4"')
check(u'اجاق     Q=0.7', E.select_size(L2, 0.7), u'1/2"')
check(u'بخاری۱   Q=1.2', E.select_size(L2, 1.2), u'1/2"')
check(u'بخاری۲   Q=0.6', E.select_size(L2, 0.6), u'1/2"')

# cumulative-tree check: 2.2 = آبگرمکن زمینی + اجاق ; 1.2 = دو بخاری
check(u'شاخه تجمعی 2.2', E.total_demand([('GWH', 1), ('GC', 1)]), 2.2)
check(u'شاخه تجمعی 1.2', E.total_demand([('H', 2)]), 1.2)

# ==== RULE 6 ==========================================================
print(u'\n=== قید علمک تا کنتور (حداقل ۱ اینچ) ===')
check(u'بدون قید  Q=0.7', E.select_size(L2, 0.7), u'1/2"')
check(u'با قید    Q=0.7', E.size_service_line(L2, 0.7), u'1"')

# ==== COLORS ==========================================================
print(u'\n=== کد رنگ سایزها ===')
for k, want in [(u'1/2"', '#000000'), (u'3/4"', '#E71224'), (u'1"', '#00A0D7'),
                (u'1 1/4"', '#66CC00'), (u'1 1/2"', '#33CCFF'), (u'2"', '#CC6600'),
                (u'2 1/2"', '#FF0066'), (u'3"', '#008C3A'), (u'4"', '#849398')]:
    check(u'رنگ %s' % k, E.color_of(k), want)

print(u'\n%s  passed=%d  failed=%d' % (u'ALL TESTS PASSED' if not failed else u'*** FAILURES ***', passed, failed))
sys.exit(1 if failed else 0)
