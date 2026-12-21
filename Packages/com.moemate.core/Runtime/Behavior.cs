using System;

namespace MoeMate
{
    public enum Activity { Idle, Drag, Seat, Walk, Sleep, Dance }

    public sealed class BehaviorOptions
    {
        public bool enableSleep,enableLocomotion;
        public bool masculine;
        public bool entrance=true, inertia=true, sway=true;
        public bool autoExpressions=true,autonomous=true;
        public float idleSwitchTime=10, idleTransitionTime=1, sleepTimer=30;
        public float randomizer=15, minWalkCycle=400, maxWalkCycle=1000, windowSpeed=2.5f;

        static float Bound(float value,float min,float max,float fallback) =>
            float.IsNaN(value) || float.IsInfinity(value)?fallback:Math.Clamp(value,min,max);
        public void Normalize()
        {
            idleSwitchTime=Bound(idleSwitchTime,3,120,10);
            idleTransitionTime=Bound(idleTransitionTime,.1f,idleSwitchTime,1);
            sleepTimer=Bound(sleepTimer,30,360,30);
            randomizer=Bound(randomizer,0,60,15);
            minWalkCycle=Bound(minWalkCycle,10,4000,400);
            maxWalkCycle=Math.Max(minWalkCycle,Bound(maxWalkCycle,10,4000,1000));
            windowSpeed=Bound(windowSpeed,0,10,2.5f);
        }
    }

    public struct Motion
    {
        public Activity State;
        public int Variant, Previous;
        public float Mix, Age, Stride, Direction, Lean, Pitch, Smile, Blink;
    }

    // Distances are measured in backing pixels. The host returns actual movement,
    // so clipping against a display edge cannot leave a walk playing in place.
    public sealed class Behavior
    {
        public const int IdlePoseCount=10;
        readonly BehaviorOptions options;
        readonly Random random;
        float untilWalk,untilBlink,still,remaining,smile,leanSpeed,pitchSpeed,stalled;
        bool autoWalkTaken;
        int direction;
        Motion motion;
        public Motion Current=>motion;
        public float Step {get;private set;}
        public Behavior(BehaviorOptions options,int seed)
        {
            this.options=options;
            random=new Random(seed);
            motion.Mix=1;
            untilBlink=Range(2,4);
            Schedule();
        }

        float Range(float min,float max)=>min+(max-min)*(float)random.NextDouble();
        void Schedule()=>untilWalk=Range(options.randomizer,2*options.randomizer);

        void Enter(Activity next)
        {
            if(next==motion.State)return;
            motion.State=next;
            motion.Age=0;
            motion.Stride=0;
            motion.Mix=1;
            motion.Previous=motion.Variant=0;
            Step=0;
            if(next!=Activity.Walk) remaining=0;
            if(next==Activity.Idle)Schedule();
        }
        public void Wake(bool react=false)
        {
            still=0;
            autoWalkTaken=false;
            if(react)smile=1.45f;
            Enter(Activity.Idle);
            Schedule();
        }
        public void Attend()
        {
            still=0;
            untilWalk=Math.Max(untilWalk,5);
        }
        public void Smile()
        {
            if(motion.State==Activity.Sleep)Wake();
            EventSmile();
            still=0;
        }
        public void EventSmile()=>smile=1.45f;
        public void Sleep()
        {
            smile=0;
            Enter(Activity.Sleep);
        }
        public void Walk(int sign,float left,float right)
        {
            if(options.windowSpeed<=0)return;
            float distance=Range(options.minWalkCycle,options.maxWalkCycle);
            if(sign==0)
            {
                bool tight=Math.Min(left,right)<Math.Max(420,distance);
                sign=tight?(right>left?1:-1):(random.Next(2)==0?-1:1);
            }
            if((sign>0?right:left)<10)sign=-sign;
            float room=sign>0?right:left;
            if(room<10) { Wake();return; }
            Enter(Activity.Walk);
            direction=sign;
            motion.Direction=sign;
            remaining=Math.Min(room,distance);
            stalled=0;
            still=0;
            autoWalkTaken=true;
        }
        public void Moved(float distance)=>Moved(distance,260);
        public void Moved(float distance,float cyclePixels)
        {
            if(!float.IsFinite(cyclePixels) || cyclePixels<=0)cyclePixels=260;
            if(motion.State!=Activity.Walk)return;
            float pixels=Math.Abs(distance);
            remaining-=pixels;
            motion.Stride+=pixels*(2*MathF.PI/cyclePixels);
            // A frame shorter than one physical pixel may round to zero.
            stalled=pixels>0?0:stalled+Math.Abs(Step);
            if(remaining<.5f || stalled>=2)Enter(Activity.Idle);
        }

        public void NextPose()
        {
            if(motion.State!=Activity.Idle && motion.State!=Activity.Seat)return;
            int count=motion.State==Activity.Idle?IdlePoseCount:3;
            motion.Previous=motion.Variant;
            motion.Variant=(motion.Variant+1)%count;
            motion.Mix=0;
            motion.Age=0;
        }

        static void Spring(ref float angle,ref float speed,float target,float dt)
        {
            // Damped spring, 0.75 Hz, damping ratio 0.5. Bound integration steps.
            const float omega=2*MathF.PI*.75f;
            while(dt>0)
            {
                float h=Math.Min(dt,1f/90);
                speed+=h*(omega*omega*(target-angle)-omega*speed);
                angle+=speed*h;
                dt-=h;
            }
        }

        public Motion Tick(float seconds,bool drag,bool seat,float dx,float dy,float left,float right,bool stationary=false)
        {
            float dt=Math.Clamp(seconds,0,.1f);
            Step=0;
            if(stationary && motion.State==Activity.Walk)Wake();
            if(drag || seat)
            {
                still=0;autoWalkTaken=false;
                Enter(drag?Activity.Drag:Activity.Seat);
            }
            else if(motion.State==Activity.Drag || motion.State==Activity.Seat)Wake();
            motion.Age+=dt;
            if(motion.State==Activity.Idle)
            {
                still+=dt;
                untilWalk-=dt;
                if(options.enableSleep && still>=options.sleepTimer) Sleep();
                else if(!stationary && options.enableLocomotion && options.randomizer>0 && untilWalk<=0 &&
                    (!options.enableSleep || !autoWalkTaken)) Walk(0,left,right);
            }
            if(motion.State==Activity.Walk)
            {
                float ramp=Math.Clamp(Math.Min(motion.Age/.38f,remaining/65),0,1);
                float ease=.18f+.82f*ramp*ramp*(3-2*ramp);
                Step=direction*Math.Min(remaining,dt*options.windowSpeed*100*ease);
            }
            if(motion.Age>=options.idleSwitchTime)NextPose();
            motion.Mix=Math.Min(1,motion.Mix+dt/options.idleTransitionTime);
            if(!options.sway)dx=dy=0;
            Spring(ref motion.Lean,ref leanSpeed,drag?Math.Clamp(-dx,-45,45):0,dt);
            Spring(ref motion.Pitch,ref pitchSpeed,drag?Math.Clamp(dy,-20,20):0,dt);
            smile=Math.Max(0,smile-dt);
            motion.Smile=Math.Min(1,smile*3);
            untilBlink-=dt;
            if(untilBlink<-.11f)untilBlink=Range(2.6f,5.8f);
            // Close faster than the lid reopens. Hold closure through a 24 Hz sample.
            float lid=Math.Clamp(untilBlink>=0?(.095f-untilBlink)/.075f:(untilBlink+.11f)/.088f,0,1);
            motion.Blink=lid*lid*(3-2*lid);
            return motion;
        }
    }
}
