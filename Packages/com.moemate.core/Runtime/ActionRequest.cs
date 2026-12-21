namespace MoeMate {
    // Shared command boundary. Arguments retain embedded colons and file paths.
    public readonly struct ActionRequest {
        public readonly string Id,Argument;
        ActionRequest(string id,string argument){Id=id;Argument=argument;}
        public static bool TryParse(string text,out ActionRequest request){
            request=default;
            if(string.IsNullOrEmpty(text) || text.IndexOf('\0')>=0)return false;
            int split=text.IndexOf(':');string id=split<0?text:text.Substring(0,split);
            if(id.Length==0)return false;
            foreach(char ch in id)if(!(ch>='a' && ch<='z' || ch>='A' && ch<='Z' || ch>='0' && ch<='9' || ch=='_'))return false;
            request=new ActionRequest(id,split<0?"":text.Substring(split+1));return true;
        }
    }
}
