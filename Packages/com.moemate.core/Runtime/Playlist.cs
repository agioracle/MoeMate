using System;
using System.Collections.Generic;

namespace MoeMate
{
    public enum PoolOrder { Sequential, Weighted, Shuffle }

    // The host constructs a new sequence after filtering unavailable clips.
    public sealed class Playlist
    {
        readonly List<int> weights=new();
        readonly List<int> bag=new();
        readonly Random random;
        readonly PoolOrder order;
        int last=-1;
        public Playlist(PoolOrder order,Random random)
        {
            this.order=order;
            this.random=random;
        }
        public void Add(int weight)=>weights.Add(Math.Clamp(weight,1,10));
        public int Next()
        {
            if(weights.Count==0)return -1;
            if(order==PoolOrder.Weighted)
            {
                int sum=0;
                foreach(int w in weights)sum+=w;
                int ticket=random.Next(sum);
                for(int i=0;i<weights.Count;i++)if((ticket-=weights[i])<0)return last=i;
            }
            if(order==PoolOrder.Shuffle)
            {
                bool fresh=bag.Count==0;
                if(fresh)for(int i=0;i<weights.Count;i++)bag.Add(i);
                int j=random.Next(bag.Count);
                if(fresh && bag.Count>1 && bag[j]==last)j=(j+1+random.Next(bag.Count-1))%bag.Count;
                last=bag[j];
                bag.RemoveAt(j);
                return last;
            }
            return last=(last+1)%weights.Count;
        }
    }
}
