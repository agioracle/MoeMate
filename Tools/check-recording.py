"""Measure capture timestamp pairing, never call this panel photon latency."""
import json,math,sys
from pathlib import Path
root=Path(sys.argv[1])
tracks=[json.loads((root/str(i)/'times.json').read_text()) for i in range(3)]
assert all(len(t)>40 and all(b>a for a,b in zip(t,t[1:])) for t in tracks)
start=max(t[0] for t in tracks);end=min(t[-1] for t in tracks)
errors=[]
for t in tracks[0]:
 if start<=t<=end:
  for peer in tracks[1:]:errors.append(min(abs(t-p) for p in peer)*1000)
errors.sort()
result=dict(frames=[len(t) for t in tracks],overlapSeconds=end-start,pairingMsP95=errors[math.ceil(.95*len(errors))-1],worstMs=max(errors),meaning='ScreenCaptureKit timestamp pairing only; no physical display or pose latency inferred')
(root/'capture.json').write_text(json.dumps(result,indent=2))
html='<!doctype html><meta charset=utf-8><title>Three-window capture</title><style>body{background:#202431;color:white;font:16px system-ui}img{width:30%;max-height:80vh;object-fit:contain}input{width:70%}</style><p>三窗口无声录制。按时间匹配最近帧，采集时间差不代表角色姿态延迟。</p><input id="t" type="range" min="0" max="240" value="0"><p id="clock"></p>'+''.join(f'<img id="i{i}">' for i in range(3))+'<script>const tracks='+json.dumps(tracks)+';const lo='+str(start)+';const end='+str(end)+';function draw(){const t=lo+(end-lo)*document.getElementById("t").value/240;document.getElementById("clock").textContent=(t-lo).toFixed(3)+" s";tracks.forEach((a,i)=>{let k=0;a.forEach((v,n)=>{if(Math.abs(v-t)<Math.abs(a[k]-t))k=n});document.getElementById("i"+i).src=i+"/"+k+".png"})}document.getElementById("t").oninput=draw;draw()</script>'
(root/'index.html').write_text(html)
print(result)
