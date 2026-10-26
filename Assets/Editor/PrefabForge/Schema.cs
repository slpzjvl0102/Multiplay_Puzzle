#nullable disable
// Portable interchange DTOs. Also compiled by Unity; no project/game component types.
using System;
using System.Collections.Generic;
namespace PrefabForge {
[Serializable] public struct Vec {public float x,y,z;public Vec(float x,float y,float z){this.x=x;this.y=y;this.z=z;}}
[Serializable] public class GeometryData {public List<Vec> vertices=new List<Vec>();public List<int> triangles=new List<int>();}
[Serializable] public class RawPrefab {public string guid="",path="",yaml="";}
[Serializable] public class Dependency {public string guid="",path="",hash="",metaHash="";}
[Serializable] public class SourceNode {public string key="",parentKey="",name="",signature="",components="";public Vec position,rotation,scale=new Vec(1,1,1);public GeometryData mesh;public bool collider,active=true,previewPlaceholder;public Vec boundsCenter,boundsSize=new Vec(1,1,1);}
[Serializable] public class Source {public string id="",snapshotId="",name="",projectPath="",unityVersion="";public bool includesMeshes;public List<RawPrefab> prefabs=new List<RawPrefab>();public List<Dependency> dependencies=new List<Dependency>();public List<SourceNode> nodes=new List<SourceNode>();public List<string> warnings=new List<string>();}
[Serializable] public class Catalog {public string format="PrefabForgeCatalog";public int version=1;public List<Source> sources=new List<Source>();}
[Serializable] public class Node {public string id=Guid.NewGuid().ToString("N"),parentId="",name="Object",sourceInstance="",snapshotId="",sourceKey="",signature="",components="";public Vec position,rotation,scale=new Vec(1,1,1);public bool active=true,colliderReview,previewPlaceholder;public Vec boundsCenter,boundsSize=new Vec(1,1,1);public string geometry="Source";public GeometryData mesh;}
[Serializable] public class Assembly {public string id=Guid.NewGuid().ToString("N"),name="Assembly";public int revision=1;public List<Node> nodes=new List<Node>();}
[Serializable] public class Instance {public string id=Guid.NewGuid().ToString("N"),assemblyId="",name="Assembly";public int revision=1;public bool modified;public Vec position,rotation,scale=new Vec(1,1,1);public List<Node> nodes=new List<Node>();}
[Serializable] public class Document {public string format="PrefabForgeDocument";public int version=2;public List<Source> sources=new List<Source>();public List<Assembly> assemblies=new List<Assembly>();public List<Instance> instances=new List<Instance>();}
[Serializable] public class Transfer {public string format="PrefabForgeTransfer";public int version=1;public string name="PrefabForge Result";public List<Source> sources=new List<Source>();public List<Node> nodes=new List<Node>();}
}


