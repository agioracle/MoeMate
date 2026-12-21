"""Check -desktopTrace -motionCheck custom logs with a saved prop and empty stomach."""
import argparse
from pathlib import Path
import re

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('logs', nargs='+', type=Path)
for path in parser.parse_args().logs:
    log = path.read_text(errors='replace')
    if not all(s in log for s in ('native=True', 'Loaded ', 'Custom GLB loaded')):
        raise SystemExit(f'{path}: missing player or custom prop')
    if re.search(r'Exception:|Shader error|import failed|NaN|Failed to create', log, re.I):
        raise SystemExit(f'{path}: check player errors')
    offers = re.findall(r'^Offer Custom fullness=([\d.]+)', log, re.M)
    done = re.findall(r'^Custom toy=(True|False) busy=False bounces=(\d+) fullness=([\d.]+)', log, re.M)
    if len(offers) != 2 or [row[:2] for row in done] != [('False','0'),('True','4')]:
        raise SystemExit(f'{path}: expected one bite and three bounces ending in release')
    snack, toy = map(float, offers)
    if not .23 <= snack <= .241 or not snack >= float(done[0][2]) >= toy >= float(done[1][2]) > .21:
        raise SystemExit(f'{path}: unexpected fullness {offers}, {done}')
    print(f'PASS {path} · food {snack:.3f}, toy {toy:.3f}, both released')
