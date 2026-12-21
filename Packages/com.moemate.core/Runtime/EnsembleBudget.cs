using System;

namespace MoeMate
{
    public static class EnsembleBudget
    {
        public static bool ValidName(string name)
        {
            if(string.IsNullOrEmpty(name) || name.Length>32)return false;
            foreach(char ch in name)
                if(!(ch>='a' && ch<='z' || ch>='0' && ch<='9' || ch=='_'))return false;
            return true;
        }
        public static int Limit(int count,int requested,bool stressed)
        {
            if(count!=1 && count!=3 && count!=9)throw new ArgumentOutOfRangeException(nameof(count));
            return Math.Min(requested,count==1?60:stressed?15:count==3?30:24);
        }
        public static void Place(ref AvatarFrame f,int index,int count,float aspect)
        {
            if(count==1)return;
            int rows=count==3 && aspect>=1.25f?1:3;
            int columns=count/rows;
            float w=2*aspect/columns,h=2f/rows;
            f.Zoom=Math.Min(.97f/rows,w*.62f);
            f.OffsetX=(index%columns-(columns-1)*.5f)*w;
            f.OffsetY=((rows-1)*.5f-index/columns)*h;
            f.Sitting=false;
        }
    }
}
