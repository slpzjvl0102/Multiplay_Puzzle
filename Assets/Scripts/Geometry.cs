using System;
using System.Collections.Generic;
using UnityEngine;

namespace PriorityVolumes {
[Serializable] public struct Box {
 public Vector3 min,max;
 public Box(Vector3 a,Vector3 b){min=a;max=b;}
 public Vector3 Center => (min+max)*.5f;
 public Vector3 Size => max-min;
 public float Volume => Size.x*Size.y*Size.z;
 public bool Contains(Vector3 p)=>p.x>=min.x&&p.y>=min.y&&p.z>=min.z&&p.x<max.x&&p.y<max.y&&p.z<max.z;
 public Box Move(Vector3 p)=>new Box(min+p,max+p);
 public static List<Box> Subtract(Box a,Box b){
  Vector3 lo=Vector3.Max(a.min,b.min), hi=Vector3.Min(a.max,b.max);
  if(hi.x<=lo.x || hi.y<=lo.y || hi.z<=lo.z)return new List<Box>{a};
  var r=new List<Box>();
  Add(r,a.min,new Vector3(lo.x,a.max.y,a.max.z));
  Add(r,new Vector3(hi.x,a.min.y,a.min.z),a.max);
  Add(r,new Vector3(lo.x,a.min.y,a.min.z),new Vector3(hi.x,lo.y,a.max.z));
  Add(r,new Vector3(lo.x,hi.y,a.min.z),new Vector3(hi.x,a.max.y,a.max.z));
  Add(r,new Vector3(lo.x,lo.y,a.min.z),new Vector3(hi.x,hi.y,lo.z));
  Add(r,new Vector3(lo.x,lo.y,hi.z),new Vector3(hi.x,hi.y,a.max.z));
  return r;
 }
 static void Add(List<Box> r,Vector3 a,Vector3 b){if(b.x-a.x>.00001f&&b.y-a.y>.00001f&&b.z-a.z>.00001f)r.Add(new Box(a,b));}
 public static List<Box> Cut(List<Box> list,Box cutter){var r=new List<Box>();foreach(var b in list)r.AddRange(Subtract(b,cutter));return r;}
}
[Serializable] public class Block {
 public int id; public Vector3 pos; public List<Box> structures=new List<Box>();
 public BlockDefinition definition;
 public Box Bounds=>definition!=null?definition.bounds.Move(pos):new Box(pos,pos+new Vector3(9,6,9));
 public Block(int i,Vector3 p,BlockDefinition source){id=i;pos=p;definition=source;}
 public Block(int i,Vector3 p){id=i;pos=p;
  // Each stair rises 0.22 m; the CharacterController can walk every tread.
  if(i==0){for(int k=0;k<10;k++)structures.Add(new Box(new Vector3(1+k*.48f,.18f,3.1f),new Vector3(1+(k+1)*.48f,.4f+k*.22f,5.1f)));
   structures.Add(new Box(new Vector3(5.8f,2.38f,3.1f),new Vector3(8,2.62f,5.1f)));structures.Add(new Box(new Vector3(6.6f,.18f,6.4f),new Vector3(7.3f,4.8f,7.1f)));}
  if(i==1){structures.Add(new Box(new Vector3(3.5f,.18f,2),new Vector3(4,4.3f,6.3f)));structures.Add(new Box(new Vector3(5.5f,.18f,3),new Vector3(6.3f,4.7f,3.8f)));
   for(int k=0;k<8;k++)structures.Add(new Box(new Vector3(1.1f,.18f,1+k*.5f),new Vector3(3,.4f+k*.22f,1+(k+1)*.5f)));
   structures.Add(new Box(new Vector3(1.1f,1.94f,5),new Vector3(7.8f,2.18f,6.4f)));}
  if(i==2){structures.Add(new Box(new Vector3(2,.18f,2),new Vector3(2.8f,4.6f,2.8f)));structures.Add(new Box(new Vector3(6,.18f,2),new Vector3(6.8f,4.6f,2.8f)));
   structures.Add(new Box(new Vector3(2,3.2f,2),new Vector3(6.8f,3.55f,3.6f)));
   structures.Add(new Box(new Vector3(5.8f,.18f,5),new Vector3(6.2f,3.3f,8)));
   for(int k=0;k<12;k++)structures.Add(new Box(new Vector3(1+k*.45f,.18f,5.7f),new Vector3(1+(k+1)*.45f,.4f+k*.22f,7.1f)));}
 }
}
public struct Piece {public Box box;public int owner;public bool shell;public int face; public Color color; public bool authored; public Piece(Box b,int o,bool s,int f){box=b;owner=o;shell=s;face=f;color=Color.white;authored=false;}}
public static class Geometry {
 public static List<Piece> Build(List<Block> blocks,List<int> order){
  var result=new List<Piece>();
  for(int rank=0;rank<order.Count;rank++){
   Block b=blocks.Find(x=>x.id==order[rank]);
   if(b.definition!=null){
    foreach(var solid in b.definition.solids){
     var parts=new List<Box>{solid.box.Move(b.pos)};
     int face=solid.face;
     if(face>=0 && face!=2){
      int axis=face/2;bool high=face%2==1;float plane=high?b.Bounds.max[axis]:b.Bounds.min[axis];
      foreach(var other in blocks){if(other.id==b.id)continue;
       if(high?other.Bounds.max[axis]>plane+.00001f:other.Bounds.min[axis]<plane-.00001f)parts=Box.Cut(parts,other.Bounds);
      }
     }
     int start=result.Count;Emit(result,parts,b,blocks,order,rank,face>=0,face);
     for(int n=start;n<result.Count;n++){var piece=result[n];piece.authored=true;piece.color=solid.color;result[n]=piece;}
    }
    continue;
   }
   foreach(var s in b.structures)Emit(result,new List<Box>{s.Move(b.pos)},b,blocks,order,rank,false,-1);
   for(int face=0;face<6;face++){
    Box slab=b.Bounds;int axis=face/2;bool high=face%2==1;
    if(high)slab.min[axis]=slab.max[axis]-.18f;else slab.max[axis]=slab.min[axis]+.18f;
    var parts=new List<Box>{slab};float plane=high?b.Bounds.max[axis]:b.Bounds.min[axis];
    // Remove only internal union boundaries. Coplanar outer walls survive.
    // Floors are owned walkable platforms, not removable internal side walls.
    foreach(var other in blocks){if(face==2||other.id==b.id)continue;
     if(high?other.Bounds.max[axis]>plane+.00001f:other.Bounds.min[axis]<plane-.00001f)parts=Box.Cut(parts,other.Bounds);
    }
    Emit(result,parts,b,blocks,order,rank,true,face);
   }
  }
  return result;
 }
 static void Emit(List<Piece> output,List<Box> parts,Block b,List<Block> blocks,List<int> order,int rank,bool shell,int face){
  for(int j=0;j<rank;j++)parts=Box.Cut(parts,blocks.Find(x=>x.id==order[j]).Bounds);
  foreach(var p in parts)output.Add(new Piece(p,b.id,shell,face));
 }
 public static int Owner(Vector3 p,List<Block> blocks,List<int> order){foreach(var id in order)if(blocks.Find(b=>b.id==id).Bounds.Contains(p))return id;return -1;}
 public static List<int> Group(List<int> order,HashSet<int> selected,bool front){var chosen=order.FindAll(selected.Contains);var rest=order.FindAll(i=>!selected.Contains(i));if(front){chosen.AddRange(rest);return chosen;}rest.AddRange(chosen);return rest;}
}
}
