// Redrive texture memory test. Data-only builder for the installed v1.0 files.
// No game assets, graphics libraries, network access or changes to the input.
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;

namespace Redrive {
public sealed class TextureBuilder {
    static int U16(byte[] d, int p) { return BitConverter.ToUInt16(d,p); }
    static int I32(byte[] d, int p) { return BitConverter.ToInt32(d,p); }
    static void Set16(byte[] d, int p, int x) { BitConverter.GetBytes(checked((ushort)x)).CopyTo(d,p); }
    static void Set32(byte[] d, int p, int x) { BitConverter.GetBytes(x).CopyTo(d,p); }
    static void Check(bool ok, string why) { if (!ok) throw new InvalidDataException(why); }
    static string Hash(byte[] d, int off, int len) {
        using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(d,off,len)).Replace("-","");
    }
    static bool Same(byte[] one, int p, byte[] two, int q, int bytes) {
        for (int k=0;k<bytes;k++) if (one[p+k]!=two[q+k]) return false;
        return true;
    }

    // The pixel ranges are packed consecutively. The GS addresses in the mip
    // table are measured in 256-byte blocks, including gaps in narrow pages.
    static readonly int[] blocks4 = {0,2,8,10,1,3,9,11,4,6,12,14,5,7,13,15,
                                     16,18,24,26,17,19,25,27,20,22,28,30,21,23,29,31};
    static readonly int[] blocks8 = {0,1,4,5,16,17,20,21,2,3,6,7,18,19,22,23,
                                     8,9,12,13,24,25,28,29,10,11,14,15,26,27,30,31};
    static int Blocks(int w,int h,int bits) {
        int ph=bits==4 ? 128:64, bw=bits==4 ? 32:16;
        int pages=(w+127)/128, end=0;
        int[] order=bits==4 ? blocks4:blocks8;
        for(int y=0;y<h;y+=16) for(int x=0;x<w;x+=bw) {
            int page=(y/ph)*pages+x/128;
            int local=((y%ph)/16)*(128/bw)+(x%128)/bw;
            end=Math.Max(end,page*32+order[local]+1);
        }
        return end;
    }
    static bool Tiled(int w,int h,int bits) {
        return w>=128 && h>=(bits==4?128:64);
    }

    // Convert logical pixels to offsets in a PSMCT32 transfer stream.
    static int Offset8(int x,int y,int w) {
        int block=(y&~15)*w+(x&~15)*2;
        int row=((y&12)>>1)+(y&1), flip=((y+2)&4);
        return block+row*w*2+((x+flip)&7)*4+((y>>1)&1)+((x>>2)&2);
    }
    static readonly int[] words={0,1,4,5,8,9,12,13};
    // For 4 bpp the page order differs from PSMCT32. Convert one page
    // through GS addresses once and cache the 128x128 nibble permutation.
    static readonly int[] nibble=Page4();
    static int[] Page4() {
        int[] transfer=new int[8192], table=new int[16384];
        for(int y=0;y<32;y++) for(int x=0;x<64;x++) {
            int gs=blocks8[(y/8)*8+x/8]*256+((y&7)/2)*64+(words[x&7]+2*(y&1))*4;
            for(int i=0;i<4;i++) transfer[gs+i]=(y*64+x)*4+i;
        }
        bool[] used=new bool[table.Length];
        for(int y=0;y<128;y++) for(int x=0;x<128;x++) {
            int flip=(y+2)&4;
            int word=words[(x&7)^flip]+2*(y&1);
            int gs=blocks4[(y/16)*4+x/32]*256+((y&15)/4)*64+word*4+((x&31)/8);
            int pos=transfer[gs]*2+((y>>1)&1);
            Check(!used[pos],"Invalid 4 bpp permutation");
            used[pos]=true; table[y*128+x]=pos;
        }
        return table;
    }
    static int Offset4(int x,int y,int w) {
        int loc=nibble[(y&127)*128+(x&127)];
        return ((y/128)*32+loc/512)*w*4+(x/128)*512+loc%512;
    }
    static byte[] Decode(byte[] src,int off,int w,int h,int bits,bool tiled) {
        byte[] ix=new byte[w*h];
        for(int y=0;y<h;y++) for(int x=0;x<w;x++) {
            int k=y*w+x;
            int p=tiled ? (bits==8 ? Offset8(x,y,w):Offset4(x,y,w)) : k;
            ix[k]=bits==8 ? src[off+p] : (byte)((src[off+p/2]>>((p&1)*4))&15);
        }
        return ix;
    }
    static byte[] Encode(byte[] ix,int w,int h,int bits,bool tiled) {
        byte[] dst=new byte[ix.Length*bits/8];
        for(int y=0;y<h;y++) for(int x=0;x<w;x++) {
            int k=y*w+x;
            int p=tiled ? (bits==8 ? Offset8(x,y,w):Offset4(x,y,w)) : k;
            if(bits==8) dst[p]=ix[k];
            else dst[p/2]|=(byte)(ix[k]<<((p&1)*4));
        }
        return dst;
    }

    // Work in premultiplied colours. Keep the centre sample's alpha (including
    // cutouts) and remap only within the original palette's matching alpha.
    sealed class Palette {
        internal readonly int[] r,g,b,a;
        readonly List<int>[] choices=new List<int>[256];
        readonly Dictionary<int,byte> matches=new Dictionary<int,byte>();
        public Palette(byte[] src,int pal,int bits) {
            int n=1<<bits;
            r=new int[n]; g=new int[n]; b=new int[n]; a=new int[n];
            for(int i=0;i<n;i++) {
                int j=(bits==8 && ((i&24)==8 || (i&24)==16))? i^24 : i;
                int p=pal+4*j;
                r[i]=src[p]; g[i]=src[p+1]; b[i]=src[p+2]; a[i]=src[p+3];
                if(choices[a[i]]==null) choices[a[i]]=new List<int>();
                choices[a[i]].Add(i);
            }
        }
        public byte Find(int red,int green,int blue,int alpha) {
            int key=(red<<24)|(green<<16)|(blue<<8)|alpha;
            byte hit;
            if(matches.TryGetValue(key,out hit)) return hit;
            int best=int.MaxValue;
            foreach(int i in choices[alpha]) {
                int dr=r[i]-red,dg=g[i]-green,db=b[i]-blue;
                int score=2*dr*dr+3*dg*dg+db*db;
                if(score<best) { best=score; hit=(byte)i; if(score==0) break; }
            }
            if(matches.Count<240000) matches.Add(key,hit);
            return hit;
        }
    }

    // Separable cubic reconstruction at quarter-pixel positions, with a
    // modest negative lobe for edge definition. Limit overshoot per channel.
    static readonly int[] filter={-12,116,28,-4};
    static int Edge(int k,int n) { return k<0?0:(k>=n?n-1:k); }
    static int Channel(int v,int den,int center) {
        int u=(v+den/2)/den;
        return Math.Max(0,Math.Min(255,Math.Max(center-36,Math.Min(center+36,u))));
    }
    static byte[] DoublePixels(byte[] ix,int w,int h,Palette pal) {
        int ww=w*2;
        int[] rows=new int[ww*h*4];
        byte[] output=new byte[ww*h*2];
        for(int y=0;y<h;y++) for(int x=0;x<ww;x++) {
            int dst=(y*ww+x)*4;
            for(int tap=0;tap<4;tap++) {
                int xx=(x>>1)+(tap-1)*((x&1)==0?-1:1);
                int i=ix[y*w+Edge(xx,w)];
                int weight=filter[tap]*pal.a[i];
                rows[dst]+=weight*pal.r[i]; rows[dst+1]+=weight*pal.g[i];
                rows[dst+2]+=weight*pal.b[i]; rows[dst+3]+=weight;
            }
        }
        for(int y=0;y<2*h;y++) for(int x=0;x<ww;x++) {
            byte orig=ix[(y>>1)*w+(x>>1)];
            int r=0,g=0,b=0,a=0;
            if(pal.a[orig]!=0) for(int tap=0;tap<4;tap++) {
                int yy=(y>>1)+(tap-1)*((y&1)==0?-1:1);
                int p=(Edge(yy,h)*ww+x)*4, f=filter[tap];
                r+=f*rows[p]; g+=f*rows[p+1]; b+=f*rows[p+2]; a+=f*rows[p+3];
            }
            output[y*ww+x]=a<8192*pal.a[orig] || a==0 ? orig :
                pal.Find(Channel(r,a,pal.r[orig]),Channel(g,a,pal.g[orig]),Channel(b,a,pal.b[orig]),pal.a[orig]);
        }
        return output;
    }

    sealed class Entry {
        public string Name;
        public int Rec,Pix,Pal,Bytes,PalBytes,W,H,Bits,Mips,Delta,Keep;
        public byte[] NewBase;
    }
    sealed class Pack {
        public int Head,Block,Start,End;
        public List<Entry> Entries=new List<Entry>();
        public Pack(byte[] d) {
            Head=0;
            while(Head+8<=d.Length && BitConverter.ToUInt32(d,Head)!=0xB0300001u) {
                int len=I32(d,Head+4);
                Check(len>=0 && len<=d.Length-Head-8,"Bad container");
                Head+=len+8;
            }
            End=Head+8+I32(d,Head+4);
            Check(End<=d.Length,"Truncated pack");
            for(int p=Head+8;p<End;) {
                int id=I32(d,p),size=I32(d,p+4);
                Check(size>=0 && size<=End-p-8,"Bad child chunk");
                if(id==0x30300003) {
                    Check(size%164==0,"Bad texture table");
                    for(int r=p+8;r<p+8+size;r+=164) {
                        Entry e=new Entry();
                        e.Rec=r; e.Name=Encoding.ASCII.GetString(d,r+8,24).Split('\0')[0];
                        e.W=U16(d,r+36); e.H=U16(d,r+38); e.Bits=d[r+40];
                        e.Pix=I32(d,r+48); e.Pal=I32(d,r+52);
                        e.Bytes=I32(d,r+56); e.PalBytes=I32(d,r+60); e.Mips=d[r+110];
                        Entries.Add(e);
                    }
                } else if(id==0x30300004) {
                    Block=p; Start=(p+8+127)&~127;
                    Check(p+8+size==End,"Unexpected chunk after pixel data");
                }
                p+=size+8;
            }
            Check(Start>0 && Entries.Count!=0,"Missing texture data");
            foreach(Entry e in Entries) {
                Check(e.Pix>=0 && e.Bytes>=0 && e.Pix+e.Bytes<=End-Start &&
                      e.Pal>=0 && e.PalBytes>=0 && e.Pal+e.PalBytes<=End-Start,"Invalid range: "+e.Name);
            }
        }
    }

    readonly Dictionary<string,byte[]> cache=new Dictionary<string,byte[]>();
    public void ClearCache() { cache.Clear(); }
    byte[] Enlarge(byte[] d,int start,Entry e) {
        int w=e.W,h=e.H,bits=e.Bits,bytes=w*h*bits/8;
        int pix=start+e.Pix,pal=start+e.Pal;
        bool tiled=d[e.Rec+85]!=0;
        Check((bits==4||bits==8) && e.PalBytes==(4<<bits) && bytes==I32(d,e.Rec+68)
              && e.Mips<6 && (w&(w-1))==0 && (h&(h-1))==0,"Unsupported texture: "+e.Name);
        string key=w+"x"+h+"-"+bits+"-"+tiled+"-"+Hash(d,pix,bytes)+Hash(d,pal,e.PalBytes);
        byte[] result;
        if(cache.TryGetValue(key,out result)) return result;
        byte[] ix=Decode(d,pix,w,h,bits,tiled);
        Check(Same(d,pix,Encode(ix,w,h,bits,tiled),0,bytes),"Input layout: "+e.Name);
        byte[] scaled=DoublePixels(ix,w,h,new Palette(d,pal,bits));
        bool newLayout=Tiled(2*w,2*h,bits);
        result=Encode(scaled,2*w,2*h,bits,newLayout);
        Check(Same(scaled,0,Decode(result,0,2*w,2*h,bits,newLayout),0,scaled.Length),"Output layout: "+e.Name);
        cache.Add(key,result);
        return result;
    }

    // An existing mip chain moves down one level, byte for byte. Textures
    // without mipmaps stay single-level. Drop any unused trailing mip padding.
    static void PatchDimensions(byte[] d,Entry e) {
        int p=e.Rec,w=e.W*2,h=e.H*2;
        int last=e.Mips==0?0:e.Mips+1;
        Set16(d,p+36,w); Set16(d,p+38,h);
        Set32(d,p+56,e.Bytes+e.Delta); Set32(d,p+68,e.NewBase.Length);
        d[p+72]++; d[p+73]++; d[p+110]=(byte)last;
        Array.Clear(d,p+84,26);
        int blocks=0,packed=0;
        for(int level=0;level<=last;level++,w/=2,h/=2) {
            int m=p+84+4*level;
            d[m]=(byte)(2*((w+127)/128));
            d[m+1]=(byte)(Tiled(w,h,e.Bits)?1:0);
            blocks+=Blocks(w,h,e.Bits);
            packed+=w*h*e.Bits/8;
            if(level<last) Set16(d,m+2,blocks);
        }
        Check(packed==e.Bytes+e.Delta,"Wrong mip chain size: "+e.Name);
        Set16(d,p+46,blocks);
    }
    static int Translate(int pos,List<Entry> changed) {
        int offset=pos;
        foreach(Entry e in changed) if(pos>=e.Pix+e.Bytes) offset+=e.Delta;
        return offset;
    }

    public int Count { get; private set; }
    public byte[] Build(byte[] src,string expected,string[] targets,bool limit1024) {
        Check(Hash(src,0,src.Length)==expected,"The input is not Redrive v1.0");
        var pack=new Pack(src);
        var wanted=new HashSet<string>(targets,StringComparer.Ordinal);
        Check(wanted.Count==targets.Length,"Duplicate selection");
        var changed=new List<Entry>();
        int growth=0;
        foreach(Entry e in pack.Entries) {
            if(!wanted.Remove(e.Name)) continue;
            if(limit1024 && (e.W>512 || e.H>512)) continue;
            e.NewBase=Enlarge(src,pack.Start,e);
            if(e.Mips>0) for(int k=0;k<=e.Mips;k++)
                e.Keep+=(e.W>>k)*(e.H>>k)*e.Bits/8;
            Check(e.Keep<=e.Bytes,"Short input mip chain: "+e.Name);
            e.Delta=e.NewBase.Length+e.Keep-e.Bytes;
            Check(e.Delta>0 && e.Delta%128==0,"Bad alignment: "+e.Name);
            changed.Add(e); growth+=e.Delta;
        }
        Check(wanted.Count==0,"Missing textures: "+String.Join(",",wanted));
        Count=changed.Count;
        changed.Sort((a,b)=>a.Pix.CompareTo(b.Pix));
        byte[] dst=new byte[src.Length+growth];
        int from=0,to=0;
        foreach(Entry e in changed) {
            int at=pack.Start+e.Pix;
            Check(at>=from,"Overlapping texture: "+e.Name);
            Buffer.BlockCopy(src,from,dst,to,at-from);
            to+=at-from;
            Buffer.BlockCopy(e.NewBase,0,dst,to,e.NewBase.Length);
            to+=e.NewBase.Length;
            Buffer.BlockCopy(src,at,dst,to,e.Keep);
            to+=e.Keep;
            from=at+e.Bytes;
        }
        Check(to-from==growth,"Total size mismatch");
        Buffer.BlockCopy(src,from,dst,to,src.Length-from);
        Set32(dst,pack.Head+4,I32(src,pack.Head+4)+growth);
        Set32(dst,pack.Block+4,I32(src,pack.Block+4)+growth);
        foreach(Entry e in pack.Entries) {
            Set32(dst,e.Rec+48,Translate(e.Pix,changed));
            Set32(dst,e.Rec+52,Translate(e.Pal,changed));
            if(e.NewBase!=null) PatchDimensions(dst,e);
        }
        var result=new Pack(dst);
        Check(result.Entries.Count==pack.Entries.Count && result.End==pack.End+growth
              && Same(src,pack.End,dst,result.End,src.Length-pack.End),"Container mismatch");
        for(int i=0;i<pack.Entries.Count;i++) {
            Entry old=pack.Entries[i],now=result.Entries[i];
            int pos=result.Start+now.Pix;
            Check(old.Name==now.Name && old.PalBytes==now.PalBytes &&
                  Same(src,pack.Start+old.Pal,dst,result.Start+now.Pal,old.PalBytes),"Palette: "+old.Name);
            if(old.NewBase!=null) {
                Check(now.W==2*old.W && now.H==2*old.H && Same(old.NewBase,0,dst,pos,old.NewBase.Length),
                      "New base: "+old.Name);
                pos+=old.NewBase.Length;
                if(old.Mips==0) continue;
            }
            Check(Same(src,pack.Start+old.Pix,dst,pos,old.NewBase==null?old.Bytes:old.Keep),"Original levels: "+old.Name);
        }
        return dst;
    }
}
}
