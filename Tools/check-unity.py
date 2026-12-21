"""Run Unity's batch test runner through Unity CLI and verify the NUnit result."""
import argparse,shlex,subprocess,xml.etree.ElementTree as ET
from pathlib import Path

p=argparse.ArgumentParser(description=__doc__)
p.add_argument('--project',type=Path,default=Path(__file__).resolve().parents[1])
p.add_argument('--mode',choices=['editor','playmode'],default='editor')
p.add_argument('--out',type=Path,default=Path('Evidence/Unity'))
a=p.parse_args();project=a.project.resolve();out=a.out.resolve();out.mkdir(parents=True,exist_ok=True)
result=out/(a.mode+'.xml');log=out/(a.mode+'.log')
if result.exists():raise SystemExit('Choose an unused output directory to avoid stale evidence')
args=['-runTests','-testPlatform','EditMode' if a.mode=='editor' else 'PlayMode','-testFilter','MoeMate',
      '-testResults',str(result),'-logFile',str(log)]
with (out/(a.mode+'-driver.log')).open('w') as driver:
    run=subprocess.run(['unity','projects','open',str(project),'--batchmode','--wait','--args',shlex.join(args)],stdout=driver,stderr=subprocess.STDOUT,timeout=900)
if not result.exists():raise SystemExit('No test results. See '+str(log))
report=ET.parse(result).getroot();count=int(report.get('total','0'));failed=int(report.get('failed','0'))
if run.returncode or count==0 or failed or report.get('result')!='Passed':raise SystemExit('Unity tests did not pass: '+str(report.attrib))
print('PASS',a.mode,count,'tests;',result)
