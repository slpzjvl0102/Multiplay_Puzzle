using System;
using System.Collections.Generic;
using System.Linq;
using PriorityVolumes;
using UnityEngine;

class Program {
 static int count;
 static void Check(bool ok,string label){if(!ok)throw new Exception("FAIL "+label);count++;Console.WriteLine("PASS "+label);}
 static Block Room(int id,Box bounds,float thickness){
  var solids=new List<SolidDefinition>();
  for(int face=0;face<6;face++){var slab=bounds;int a=face/2;if(face%2==1)slab.min[a]=slab.max[a]-thickness;else slab.max[a]=slab.min[a]+thickness;solids.Add(new SolidDefinition{box=slab,face=face});}
  return new Block(id,Vector3.zero,new BlockDefinition{bounds=bounds,solids=solids.ToArray(),gimmicks=Array.Empty<GimmickDefinition>()});
 }
 static void Main(){
  foreach(int face in new[]{0,1,3,4,5})foreach(float thick in new[]{.18f,.6f})foreach(float overlap in new[]{0f,.018f})foreach(bool reverse in new[]{false,true}){
   var a=Room(0,new Box(Vector3.zero,Vector3.one*9),thick);int axis=face/2,t=(axis+1)%3;bool high=face%2==1;
   var bb=a.Bounds;if(high){bb.min[axis]=9-overlap;bb.max[axis]=18;}else{bb.min[axis]=-9;bb.max[axis]=overlap;}bb.max[t]=9-thick*.25f;
   var b=Room(1,bb,thick);var rooms=new List<Block>{a,b};var order=reverse?new List<int>{1,0}:new List<int>{0,1};var result=Geometry.Build(rooms,order);
   var point=Vector3.one*4.5f;point[axis]=high?9-thick*.5f:thick*.5f;point[t]=9-thick*.5f;
   Check(!result.Any(p=>p.owner==0&&p.face>=0&&p.face!=2&&p.box.Contains(point)),"No adjacent shell corner face="+face+" thickness="+thick+" overlap="+overlap+" reverse="+reverse);
   var outside=point;outside[t]=9-thick*.1f;
   Check(result.Any(p=>p.owner==0&&p.box.Contains(outside)),"Exterior shell outside opening is preserved");
  }
  var original=Room(0,new Box(Vector3.zero,Vector3.one*9),.18f);
  var same=Room(1,original.Bounds,.18f);
  foreach(var order in new[]{new List<int>{0,1},new List<int>{1,0}})Check(Geometry.Build(new List<Block>{original,same},order).All(p=>p.owner==order[0]),"Identical room priority retained");
  var neighbour=Room(1,new Box(new Vector3(8.982f,0,0),new Vector3(18,8.95f,9)),.18f);
  var sample=new Vector3(8.9f,8.9f,4.5f);
  original.definition.solids=original.definition.solids.Concat(new[]{new SolidDefinition{box=new Box(sample-Vector3.one*.01f,sample+Vector3.one*.01f),face=-1}}).ToArray();
  var pieces=Geometry.Build(new List<Block>{original,neighbour},new List<int>{0,1});
  Check(pieces.Any(p=>p.owner==0&&p.face==-1&&p.box.Contains(sample)),"Authored Interior is not erased as a corner");
  Check(pieces.Any(p=>p.owner==0&&p.face==2&&p.box.Contains(new Vector3(8.9f,.09f,4.5f))),"Priority-owned floor retained");
  Check(Geometry.Owner(sample,new List<Block>{original,neighbour},new List<int>{0,1})==0,"Volume ownership unchanged");
  Console.WriteLine("TOTAL: "+count+" passed (actual Geometry.cs, Unity managed Vector3; no Editor started)");
 }
}
