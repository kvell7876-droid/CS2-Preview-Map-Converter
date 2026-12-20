using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace PreviewConverter {
internal sealed class Vpk {
    internal const string Prefix="workshop_preview_";
    internal class Part {
        public string File,Key;
        public long Pos,Len;
        public uint CRC;
        public byte[] Bytes;
        public Part Sub(long start,long count) {
            Check(start>=0&&count>=0&&start+count<=Len,"VPK data is out of bounds.");
            return new Part {File=File,Pos=Pos+start,Len=count};
        }
        public byte[] Load(int limit) {
            Check(Len<=limit,"This VPK block is too large.");
            using(var f=System.IO.File.OpenRead(File)){
                f.Position=Pos;
                var b=new BinaryReader(f).ReadBytes((int)Len);
                Check(b.Length==Len,"The map download is incomplete.");
                return b;
            }
        }
    }
    internal string Source;
    internal List<Part> Files=new List<Part>();
    internal Part Data;
    internal string[] Names;
    internal bool Nested;
    static void Check(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
    static readonly StringComparer Ord=StringComparer.Ordinal;
    static uint U(byte[] b,int i){return BitConverter.ToUInt32(b,i);}
    static void Put(byte[] b,int i,long v){BitConverter.GetBytes(checked((uint)v)).CopyTo(b,i);}
    static string Str(byte[] b,ref int i){
        int j=Array.IndexOf(b,(byte)0,i);
        Check(j>=i&&j-i<=4096,"Invalid string in the VPK index.");
        string s=new UTF8Encoding(false,true).GetString(b,i,j-i);i=j+1;return s;
    }
    static string Ref(byte[] b,int i){int p=checked(i+(int)U(b,i));return Str(b,ref p);}
    static readonly uint[] Table=Enumerable.Range(0,256).Select(x=>{
        uint c=(uint)x;for(int j=0;j<8;j++)c=(c>>1)^((c&1)==0?0:0xedb88320u);return c;
    }).ToArray();
    static uint Crc(uint c,byte[] b,int n){
        for(int i=0;i<n;i++)c=Table[(c^b[i])&255]^(c>>8);return c;
    }
    internal static string Resolve(string raw){
        string file=Path.GetFullPath(raw.Trim().Trim('"'));
        if(Directory.Exists(file)){
            var opts=Directory.GetFiles(file,"*.vpk").Where(x=>!Regex.IsMatch(x,@"_\d{3}\.vpk$",RegexOptions.IgnoreCase)).ToArray();
            Check(opts.Length==1,"Select a specific .vpk file in this folder.");file=opts[0];
        }
        string index=Regex.Replace(file,@"_\d{3}\.vpk$","_dir.vpk",RegexOptions.IgnoreCase);
        if(File.Exists(index))file=index;
        Check(File.Exists(file)&&file.EndsWith(".vpk",StringComparison.OrdinalIgnoreCase),"Choose a .vpk file or a folder containing one map.");
        return file;
    }
    internal static Vpk Inspect(string raw){
        var path=Resolve(raw);
        var v=new Vpk(new Part{File=path,Len=new FileInfo(path).Length},true);
        var names=v.Files.Where(e=>Regex.IsMatch(e.Key,@"^maps/[^/]+\.vmap_c$")).Select(e=>Path.GetFileNameWithoutExtension(e.Key)).ToArray();
        if(names.Length==0){
            v.Nested=true;
            names=v.Files.Where(e=>Regex.IsMatch(e.Key,@"^maps/[^/]+\.vpk$")).OrderByDescending(e=>e.Len).Select(e=>Path.GetFileNameWithoutExtension(e.Key)).ToArray();
        }
        Check(names.Length>0,"No CS2 map found in this archive.");
        v.Names=names;return v;
    }
    Vpk(Part src,bool split){
        Source=src.File;
        var h=src.Sub(0,28).Load(28);
        Check(U(h,0)==0x55aa1234&&U(h,4)==2,"Choose a VPK v2 archive. For a split archive, select the _dir.vpk file.");
        byte[] tree=src.Sub(28,U(h,8)).Load(64*1024*1024);
        Data=src.Sub(28+tree.Length,U(h,12));int i=0;
        var parts=new Dictionary<int,Part>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for(string ext;(ext=Str(tree,ref i))!="";)
        for(string dir;(dir=Str(tree,ref i))!="";)
        for(string name;(name=Str(tree,ref i))!="";){
            string key=dir+"/"+name+"."+ext;
            Check(!key.Contains("..")&&!key.Contains(":")&&!key.Contains("\\")&&!key.StartsWith("/")&&seen.Add(key),"Ambiguous archive path: "+key);
            Check(BitConverter.ToUInt16(tree,i+4)==0&&BitConverter.ToUInt16(tree,i+16)==65535,"VPK files with preload data are unsupported.");
            int arch=BitConverter.ToUInt16(tree,i+6);
            Part part=Data;
            if(arch!=32767){
                Check(split&&Source.EndsWith("_dir.vpk",StringComparison.OrdinalIgnoreCase),"Could not find the split archive index.");
                if(!parts.TryGetValue(arch,out part)){
                    string p=Source.Substring(0,Source.Length-7)+arch.ToString("D3")+".vpk";
                    Check(File.Exists(p),"Missing archive part: "+Path.GetFileName(p));
                    parts[arch]=part=new Part{File=p,Len=new FileInfo(p).Length};
                }
            }
            var e=part.Sub(U(tree,i+8),U(tree,i+12));e.Key=key;e.CRC=U(tree,i);Files.Add(e);i+=18;
        }
        Check(i==tree.Length,"Invalid VPK directory size.");
    }
    // Source 2 resource IDs use MurmurHash64B with seed 0xEDABCDEF.
    static uint M(uint x){return unchecked(x*0x5bd1e995u);}
    static uint Word(byte[] b,ref int i){uint k=M(U(b,i));i+=4;return M(k^(k>>24));}
    static ulong Id(string s){
        byte[] b=Encoding.UTF8.GetBytes(s.ToLowerInvariant());int i=0;
        uint h=0xedabcdefu^(uint)b.Length,g=0;
        while(i+8<=b.Length){h=M(h)^Word(b,ref i);g=M(g)^Word(b,ref i);}
        if(i+4<=b.Length)h=M(h)^Word(b,ref i);
        if(i<b.Length){for(int j=i;j<b.Length;j++)g^=(uint)b[j]<<(8*(j-i));g=M(g);}
        h=M(h^(g>>18));g=M(g^(h>>22));h=M(h^(g>>17));g=M(g^(h>>19));
        return ((ulong)h<<32)|g;
    }
    static int Pad(long n){return (int)((16-n%16)%16);}
    static byte[] Patch(Part entry,string old,string dest,List<string> deps){
        byte[] d=entry.Load(8*1024*1024);string err="Unsupported resource format: "+entry.Key;
        Check(~Crc(uint.MaxValue,d,d.Length)==entry.CRC&&U(d,0)==d.Length&&U(d,12)==3&&U(d,52)==12&&U(d,20)==32,err);
        Check(Encoding.ASCII.GetString(d,16,4)=="RERL"&&Encoding.ASCII.GetString(d,28,4)=="RED2"&&Encoding.ASCII.GetString(d,40,4)=="DATA",err);
        int n=(int)U(d,56),r=64+n*16,dat=44+(int)U(d,44),red=32+(int)U(d,32);
        Check(n>0&&n<=256&&red>=r&&dat>=red&&dat+U(d,48)==d.Length&&U(d,dat+12)==n,err);
        byte[] head=d.Take(r).ToArray(),dh=d.Skip(dat).Take(16+4*n).ToArray();
        var names=new MemoryStream();
        for(int k=0;k<n;k++){
            int j=64+16*k;string s=Ref(d,j+8);
            Check(s==Ref(d,dat+16+4*k)&&s.StartsWith(old+"/",StringComparison.Ordinal)&&Id(s)==BitConverter.ToUInt64(d,j),err);
            string path=dest+s.Substring(old.Length);deps.Add(path+"_c");
            BitConverter.GetBytes(Id(path)).CopyTo(head,j);
            BitConverter.GetBytes(r+names.Length-j-8).CopyTo(head,j+8);
            Put(dh,16+4*k,4*(n-k)+names.Length);
            byte[] t=Encoding.UTF8.GetBytes(path+"\0");names.Write(t,0,t.Length);
        }
        var b=new MemoryStream();b.Write(head,0,r);names.WriteTo(b);int size=(int)b.Length;
        int rs=size+Pad(size);b.Position=rs;b.Write(d,red,dat-red);int ds=(int)b.Position;
        b.Write(dh,0,dh.Length);names.WriteTo(b);var m=b.ToArray();
        Put(m,0,m.Length);Put(m,24,size-52);Put(m,32,rs-32);Put(m,44,ds-44);Put(m,48,m.Length-ds);
        return m;
    }
    internal static string Target(string folder,string suffix){
        Check(Regex.IsMatch(suffix,@"\A[a-zA-Z0-9_]+\z"),"Use letters A–Z, numbers and underscores only.");
        Check(!suffix.StartsWith(Prefix,StringComparison.OrdinalIgnoreCase),"The prefix is already included.");
        Check(Directory.Exists(folder),"Select an existing output folder.");
        string path=Path.Combine(folder,Prefix+suffix.ToLowerInvariant()+".vpk");
        Check(!File.Exists(path),"This map already exists. Enter a different name.");
        return path;
    }
    class Row {
        public string Dir,Name,Ext;
        public uint CRC,Off,Len;
    }
    class Layout {
        public List<Part> Blocks=new List<Part>();
        public Dictionary<string,Row> Rows=new Dictionary<string,Row>(StringComparer.OrdinalIgnoreCase);
        public long End;
        public long Add(Part e){
            End+=Pad(End);long start=End;End+=e.Len;
            Check(End<=uint.MaxValue,"The map exceeds the 4 GiB limit for a single VPK.");
            Blocks.Add(e);return start;
        }
        public void Link(string key,Part e,long off){
            Check(!Rows.ContainsKey(key),"Duplicate map path: "+key);
            int cut=key.LastIndexOf('/'),dot=key.LastIndexOf('.');
            Rows.Add(key,new Row{Dir=key.Substring(0,cut),Name=key.Substring(cut+1,dot-cut-1),Ext=key.Substring(dot+1),CRC=e.CRC,Off=checked((uint)off),Len=checked((uint)e.Len)});
        }
        public byte[] Tree(bool nested){
            var ms=new MemoryStream();var w=new BinaryWriter(ms);
            Action<string> str=s=>w.Write(Encoding.UTF8.GetBytes(s+"\0"));
            IEnumerable<Row> rows=Rows.Values;
            if(nested)rows=rows.OrderBy(r=>r.Ext,Ord).ThenBy(r=>r.Dir,Ord).ThenBy(r=>r.Name,Ord);
            foreach(var group in rows.GroupBy(r=>r.Ext)){
                str(group.Key);
                foreach(var dir in group.GroupBy(r=>r.Dir).OrderBy(g=>g.Key,Ord)){
                    str(dir.Key);
                    foreach(var r in dir){str(r.Name);w.Write(r.CRC);w.Write((ushort)0);w.Write((ushort)32767);w.Write(r.Off);w.Write(r.Len);w.Write((ushort)65535);}
                    str("");
                }str("");
            }str("");return ms.ToArray();
        }
    }
    internal string Build(string selected,string suffix,string folder,Action<int,string> progress){
        string target=Target(folder,suffix);
        string old="maps/"+selected,dest="maps/"+Path.GetFileNameWithoutExtension(target);
        Check(Names.Contains(selected),"Select a map in this archive.");
        progress(1,"Checking map structure");
        var map=Nested?new Vpk(Files.Single(x=>x.Key==old+".vpk"),false):this;
        var orig=map.Files.ToDictionary(e=>e.Key);
        Check(orig.ContainsKey(old+".vmap_c"),"Main map not found: "+selected);
        Check(!map.Files.Any(e=>e.File!=map.Data.File),"Split scene data is unsupported.");
        var layout=new Layout();layout.Add(map.Data);
        var deps=new List<string>();var edits=new Dictionary<string,Tuple<Part,long>>();
        foreach(string rest in new[]{"/world.vrman_c","/world_physics.vrman_c"}){
            Check(orig.ContainsKey(old+rest),"Resource not found: "+old+rest);
            var bytes=Patch(orig[old+rest],old,dest,deps);
            var patch=new Part{Bytes=bytes,Len=bytes.Length,CRC=~Crc(uint.MaxValue,bytes,bytes.Length)};
            edits[dest+rest]=Tuple.Create(patch,layout.Add(patch));
        }
        foreach(var e in map.Files){
            long pos=e.Pos-map.Data.Pos;
            if(e.Key.StartsWith(old+"/",StringComparison.Ordinal)){
                layout.Link(e.Key,e,pos);
                var renamed=dest+e.Key.Substring(old.Length);
                if(edits.ContainsKey(renamed))layout.Link(renamed,edits[renamed].Item1,edits[renamed].Item2);else layout.Link(renamed,e,pos);
            }else if(e.Key.StartsWith(old+".",StringComparison.Ordinal))layout.Link(dest+e.Key.Substring(old.Length),e,pos);
            else layout.Link(e.Key,e,pos);
        }
        if(Nested)foreach(var e in Files){
            if(e.Key==old+".vpk"||e.Key.StartsWith(" /"))continue;
            var pos=layout.Add(e);layout.Link(e.Key,e,pos);
            if(e.Key==old+".sareverb"||e.Key==old+".sapaths"||e.Key==old+".los")layout.Link(dest+e.Key.Substring(old.Length),e,pos);
            if(e.Key.EndsWith(".vpk")&&e.Key.IndexOf("sky",StringComparison.OrdinalIgnoreCase)>=0){
                var sky=new Vpk(e,false);
                foreach(var f in sky.Files)layout.Link(f.Key,f,pos+f.Pos-e.Pos);
            }
        }
        foreach(var s in deps)Check(layout.Rows.ContainsKey(s),"Missing resource: "+s);
        var tree=layout.Tree(Nested);byte[] header=new byte[28];
        Put(header,0,0x55aa1234);Put(header,4,2);Put(header,8,tree.Length);Put(header,12,layout.End);Put(header,20,48);
        var drive=new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder)));
        Check(drive.AvailableFreeSpace>layout.End+tree.Length+76,"Not enough free disk space.");
        string tmp=Path.Combine(folder,".cs2preview-"+Guid.NewGuid().ToString("N")+".tmp");
        var buf=new byte[1024*1024];int last=0;
        try{
            using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072))
            using(var md=MD5.Create())
            using(var sum=MD5.Create()){
                Action<byte[],int> write=(arr,n)=>{output.Write(arr,0,n);md.TransformBlock(arr,0,n,null,0);};
                write(header,28);write(tree,tree.Length);
                var handles=new Dictionary<string,FileStream>();
                try{
                    foreach(var part in layout.Blocks){
                        int pad=Pad(output.Position-28-tree.Length);
                        if(pad>0)write(new byte[pad],pad);
                        if(part.Bytes!=null){write(part.Bytes,part.Bytes.Length);continue;}
                        FileStream stream;
                        if(!handles.TryGetValue(part.File,out stream))handles.Add(part.File,stream=File.OpenRead(part.File));
                        stream.Position=part.Pos;
                        for(long left=part.Len;left>0;){
                            int n=stream.Read(buf,0,(int)Math.Min(left,buf.Length));Check(n>0,"Unexpected end of VPK file.");write(buf,n);left-=n;
                            int pct=3+(int)(output.Position*63/layout.End);
                            if(pct>last){last=pct;progress(pct,"Copying resources");}
                        }
                    }
                }finally{foreach(var f in handles.Values)f.Dispose();}
                Check(output.Position==28+tree.Length+layout.End,"Unexpected output size.");
                write(sum.ComputeHash(tree),16);write(sum.ComputeHash(new byte[0]),16);
                md.TransformFinalBlock(new byte[0],0,0);output.Write(md.Hash,0,16);
            }
            var copy=new Vpk(new Part{File=tmp,Len=new FileInfo(tmp).Length},false);
            Check(copy.Files.Count==layout.Rows.Count,"The output file count has changed.");
            var unique=new HashSet<long>();int count=0;
            using(var f=File.OpenRead(tmp))foreach(var e in copy.Files){
                var r=layout.Rows[e.Key];Check(r.Len==e.Len&&r.Off==e.Pos-copy.Data.Pos&&r.CRC==e.CRC,"Invalid entry: "+e.Key);
                int pct=67+(++count)*32/copy.Files.Count;
                if(pct>last){last=pct;progress(pct,"Verifying files and checksums");}
                if(e.Len>0&&!unique.Add(e.Pos)&&e.Key.StartsWith(dest+"/")&&!e.Key.EndsWith(".vrman_c")){
                    Part other;
                    if(orig.TryGetValue(old+e.Key.Substring(dest.Length),out other)&&other.Pos-map.Data.Pos==r.Off&&other.CRC==r.CRC&&other.Len==r.Len)continue;
                }
                f.Position=e.Pos;uint c=uint.MaxValue;
                for(long left=e.Len;left>0;){
                    int n=f.Read(buf,0,(int)Math.Min(left,buf.Length));Check(n>0,"Incomplete output file.");c=Crc(c,buf,n);left-=n;
                }
                Check(~c==e.CRC,"CRC mismatch: "+e.Key);
            }
            File.Move(tmp,target);
            return target;
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
}


