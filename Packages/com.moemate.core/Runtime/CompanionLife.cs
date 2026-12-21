using System;

namespace MoeMate
{
    public enum Prop { None, Smoothie, Cake, Ball, Custom }
    public enum Gesture { None, Observe, Stretch, Yawn }

    public struct Reaction
    {
        public bool Reaching;
        public float ToyX,ToyY;
        public float Scan,Stretch,Yawn,Chew,Delight,Bounce,Fatigue,Bashful;
    }

    // All timers use foreground player time. Food affects only the active profile.
    public sealed class CompanionLife
    {
        public Prop Item {get;private set;}
        public Gesture Action {get;private set;}
        public float Fullness {get;private set;}
        public float Scale {get;private set;}
        public int Bounces {get;private set;}
        public float BallHeight {get;private set;}
        public float BallX {get;private set;}
        public bool CustomToy {get;set;}
        public bool IsToy=>Item==Prop.Ball || (Item==Prop.Custom && CustomToy);
        public bool Consumed=>bite>0;
        public float BiteProgress=>Consumed?Math.Clamp((1.65f-bite)/.16f,0,1):0;
        public bool Busy=>Item!=Prop.None || bite>0;
        float age,delay=5,phase,bite,cooldown,energy,velocity,side;
        int sequence;
        public CompanionLife(float fullness=0)=>Fullness=float.IsFinite(fullness)?Math.Clamp(fullness,0,1):0;
        public void Select(Prop prop)
        {
            if(prop!=Prop.None && prop==Item)prop=Prop.None;
            Item=prop;age=Scale=bite=BallHeight=BallX=velocity=0;
            Bounces=0;
            Interrupt();
        }
        public void Interrupt(){Action=Gesture.None;phase=0;delay=5;}
        public void Perform(Gesture action)
        {
            if(Busy)return;
            Action=action;phase=0;
        }
        public bool Offer(bool near,float direction)
        {
            if(!near || Item==Prop.None || age<.25f || bite>0 || cooldown>0)return false;
            if(IsToy)
            {
                if(Bounces>0)return false;
                velocity=1.2f;side=direction<0?-1:1;Bounces=1;
            }
            else
            {
                if(Fullness>=.98f)return false;
                Fullness=Math.Min(1,Fullness+(Item==Prop.Cake?.35f:.24f));
                bite=1.65f;
                energy=Math.Max(0,energy-.15f);
            }
            cooldown=.35f;
            return true;
        }
        public Reaction Tick(float delta,Activity state,bool occupied,bool autonomous,float pace=1)
        {
            float dt=Math.Clamp(delta,0,.1f);
            bool sleep=state==Activity.Sleep;
            bool idle=state==Activity.Idle || state==Activity.Seat;
            if(!idle && Busy)Select(Prop.None);
            if(!idle || occupied || Busy || !autonomous)Interrupt();
            energy=Math.Clamp(energy+dt*(sleep?-.065f:state==Activity.Walk?.015f:.004f),0,1);
            Fullness=Math.Max(0,Fullness-dt/600);
            cooldown=Math.Max(0,cooldown-dt);
            bite=Math.Max(0,bite-dt);
            var r=new Reaction{Fatigue=energy};
            if(Item!=Prop.None)
            {
                age+=dt;
                Scale=Math.Min(1,age/.25f);
                if(bite>0)Scale=(1-.28f*BiteProgress)*Math.Clamp((bite-1.15f)/.2f,0,1);
                if(Bounces>0)
                {
                    // Consume the fraction before impact separately to preserve the rebound at low FPS.
                    float remaining=dt;
                    while(remaining>0 && Item!=Prop.None)
                    {
                        const float gravity=3.8f;
                        float impact=(velocity+MathF.Sqrt(velocity*velocity+2*gravity*BallHeight))/gravity;
                        float step=Math.Min(impact,remaining);
                        BallHeight=Math.Max(0,BallHeight+(velocity-.5f*gravity*step)*step);
                        velocity-=gravity*step;
                        BallX+=side*.38f*step;
                        remaining-=step;
                        if(step<impact)break;
                        BallHeight=0;velocity*=-.66f;side=-side;
                        if(++Bounces>3)Item=Prop.None;
                    }
                    r.Bounce=BallHeight;
                }
                if((Scale<=0 && bite>0) || age>=15)Item=Prop.None;
            }
            if(bite>0)
            {
                float elapsed=1.65f-bite;
                r.Chew=(.5f+.5f*MathF.Sin(15*elapsed))*Math.Min(1,bite*3);
                r.Delight=Math.Clamp(elapsed*2,0,1)*Math.Min(1,bite*2);
            }
            if(idle && !occupied && !Busy && autonomous)
            {
                if(Action==Gesture.None && (delay-=dt*pace)<=0)
                    Perform((Gesture)(1+sequence++%3));
                if(Action!=Gesture.None)
                {
                    phase+=dt/(Action==Gesture.Stretch?3.6f:2.8f);
                    float envelope=MathF.Sin(MathF.PI*Math.Min(1,phase));
                    if(Action==Gesture.Observe)r.Scan=envelope*MathF.Sin(2*MathF.PI*phase);
                    if(Action==Gesture.Stretch)r.Stretch=envelope*envelope;
                    if(Action==Gesture.Yawn)r.Yawn=envelope*envelope;
                    if(phase>=1){Interrupt();delay=6+3*(1-energy);}
                }
            }
            return r;
        }
    }
}
