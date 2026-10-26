using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;
using PriorityVolumes;

public static class CoopBootstrapSetup {
 public const string Bootstrap="Assets/Bootstrap.unity";
 public static bool VerificationBuild;
 public static StageSceneEntry[] VerificationStages()=>new[]{
  new StageSceneEntry{stageId="scene-test-1",displayName="Scene Test 1",scenePath=CoopPrototype2Assets.Fixture},
  new StageSceneEntry{stageId="scene-test-2",displayName="Scene Test 2",scenePath=CoopInventoryTests.Fixture},
  new StageSceneEntry{stageId="scene-test-3",displayName="Scene Test 3",scenePath=CoopPrototype2Assets.Fixture}};
 [MenuItem("Coop/Bootstrap/Create Bootstrap (preserve open Scene)")]
 public static void Create(){
  if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first");
  if(!File.Exists(Bootstrap)){
   var original=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
   try{
    var g=new GameObject("GameSessionManager");SceneManager.MoveGameObjectToScene(g,scene);var m=g.AddComponent<GameSessionManager>();
    m.stages=new[]{new StageSceneEntry{stageId="coop",displayName="Stage01",scenePath="Assets/Stage01.unity"}};
    m.loadingPresentation=new GameObject("Loading Camera and Light");m.loadingPresentation.transform.SetParent(g.transform,false);
    var camera=new GameObject("Loading Camera").AddComponent<Camera>();camera.transform.SetParent(m.loadingPresentation.transform,false);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
    var light=new GameObject("Loading Light").AddComponent<Light>();light.transform.SetParent(m.loadingPresentation.transform,false);light.type=LightType.Directional;
    EditorSceneManager.SaveScene(scene,Bootstrap);
   }finally{EditorSceneManager.CloseScene(scene,true);SceneManager.SetActiveScene(original);}
  }
  var existing=EditorBuildSettings.scenes.Where(s=>s.path!=Bootstrap).ToList();
  if(!existing.Any(s=>s.path=="Assets/Stage01.unity"))existing.Add(new EditorBuildSettingsScene("Assets/Stage01.unity",true));
  existing.Insert(0,new EditorBuildSettingsScene(Bootstrap,true));EditorBuildSettings.scenes=existing.ToArray();
 }
 [MenuItem("Coop/Bootstrap/Build Isolated Network Verification Player")]
 public static void BuildVerification(){
  if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first");
  Directory.CreateDirectory("work/BootstrapVerificationPlayer");Directory.CreateDirectory("Verification");
  VerificationBuild=true;
  try{var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Bootstrap,CoopPrototype2Assets.Fixture,CoopInventoryTests.Fixture},target=BuildTarget.StandaloneWindows64,locationPathName="work/BootstrapVerificationPlayer/Coop.exe",options=BuildOptions.Development});
   File.WriteAllText("Verification/bootstrap-build.txt",report.summary.result+" errors="+report.summary.totalErrors);
   if(report.summary.result!=BuildResult.Succeeded)throw new BuildFailedException("Bootstrap test Build failed");
  }finally{VerificationBuild=false;}
 }
}
public sealed class CoopBootstrapTestBuildProcessor:IProcessSceneWithReport {
 public int callbackOrder=>0;
 public void OnProcessScene(Scene scene,BuildReport report){
  if(!CoopBootstrapSetup.VerificationBuild||scene.path!=CoopBootstrapSetup.Bootstrap)return;
  foreach(var m in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<GameSessionManager>()))m.stages=CoopBootstrapSetup.VerificationStages();
 }
}
