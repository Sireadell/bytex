"""Independent reference values for ChoppinessIndexTests.

Exact rational arithmetic (fractions.Fraction) for the true ranges, the window range and the ratio,
then Python's decimal module at 60 significant digits for the logarithms. Shares no code with the C#
indicator. Run: python3 -I chop_reference.py <path to tests/Bytex.Indicators.Tests/Support/Series.cs>
"""
import re
import sys
from decimal import Decimal, getcontext
from fractions import Fraction as F

getcontext().prec = 60


def chop(bars, period):
    """bars: list of (high, low, close) as Fractions. Returns a list (None while warming up)."""
    out = []
    trs = []
    for i, (h, l, c) in enumerate(bars):
        tr = h - l if i == 0 else max(h, bars[i - 1][2]) - min(l, bars[i - 1][2])
        trs.append(tr)
        if i < period - 1:
            out.append(None)
            continue
        window = bars[i - period + 1:i + 1]
        rng = max(b[0] for b in window) - min(b[1] for b in window)
        if rng == 0:
            out.append("flat")
            continue
        ratio = sum(trs[i - period + 1:i + 1]) / rng
        value = 100 * (Decimal(ratio.numerator) / Decimal(ratio.denominator)).ln() / Decimal(period).ln()
        out.append((ratio, value))
    return out


def show(name, bars, period):
    print(f"# {name}, period {period}")
    for i, r in enumerate(chop(bars, period)):
        if r is None:
            continue
        if r == "flat":
            print(f"  bar {i + 1}: flat window")
        else:
            print(f"  bar {i + 1}: ratio {r[0]}  value {r[1]:.30f}")


def b(*rows):
    return [tuple(F(str(x)) for x in row) for row in rows]


show("starter case 1", b((2, 1, 2), (3, 2, 3)), 2)
show("starter case 2", b((2, 0, 1), (2, 0, 1)), 2)
show("hand table", b((10, 8, 9), (12, 9, 11), (11, 7, 8), (20, 18, 19), (19, 15, 16), (17, 16, 16.5)), 3)
show("raw values", b((10, 10, 10), (12, 12, 12), (11, 11, 11), (13, 13, 13)), 3)
show("gap into a flat window", b((12, 10, 12), (5, 5, 5), (5, 5, 5), (6, 5, 6)), 2)
show("large range leaves", b(("1e27", 0, 0), ("0.0003", "0.0001", "0.0002"), ("0.0004", "0.0002", "0.0003")), 2)

if len(sys.argv) > 1:
    text = open(sys.argv[1], encoding="utf-8").read()
    block = text[text.index("Bars ="):]
    rows = re.findall(r"new\(([\d.]+)m, ([\d.]+)m, ([\d.]+)m, ([\d.]+)m, ([\d.]+)m\)", block)
    series = [(F(h), F(l), F(c)) for _, h, l, c, _ in rows]
    assert len(series) == 40, len(series)
    show("Series.Bars", series, 14)
