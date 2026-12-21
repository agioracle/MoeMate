"""Check actual two-bone corrections from a completed desktop walk."""
import pathlib, re, sys

for path in sys.argv[1:]:
    log=pathlib.Path(path).read_text(errors='replace')
    if 'native=True' not in log or 'Exception:' in log or 'Motion import failed' in log:
        raise SystemExit('Invalid player run: '+path)
    if not re.search(r'VRMA Walk .*bones=17 .*result=Applied',log):
        raise SystemExit('No Stroll motion: '+path)
    rows=re.findall(r'Ground frames=(\d+) target=([\d.]+) solved=([\d.]+)',log)
    if not rows:
        raise SystemExit('Wait for the walk to finish')
    for n,raw,ik in rows:
        if int(n)<10 or not 0<=float(ik)<float(raw):
            raise SystemExit(f'Check foot targets: {n}, {raw}, {ik}')
        print(f'{path}: {n} walking frames, mean ankle target error {raw} → {ik} px')
