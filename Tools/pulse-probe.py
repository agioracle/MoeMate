"""Write a mono diagnostic impulse train, no music or recorded material."""
import argparse, wave, random, struct
parser=argparse.ArgumentParser()
parser.add_argument('path')
parser.add_argument('--bpm',type=int,default=120,choices=(90,100,120,150))
args=parser.parse_args()
rate=48000
randomizer=random.Random(19)
width=rate//16
block=rate*60//args.bpm
with wave.open(args.path,'wb') as out:
    out.setparams((1,2,rate,0,'NONE','not compressed'))
    for _ in range(22):
        out.writeframes(b''.join(struct.pack('<h',int(randomizer.uniform(-1700,1700)*(1-i/width))) for i in range(width)))
        out.writeframes(bytes((block-width)*2))
