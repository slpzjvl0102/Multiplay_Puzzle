using System;
using System.Linq;
using UnityEngine;

namespace PriorityVolumes
{
    public partial class CoopPrototype
    {
        GameSessionManager sessionManager;

        public bool SessionHost => host;

        public CoopWorld SessionWorld => state;

        bool SceneLoading => sessionManager && sessionManager.Transitioning;

        public void InitializeSession(GameSessionManager manager, CoopMapAuthoring source, CoopWorld snapshot)
        {
            sessionManager = manager;
            link = manager.Link;
            Initialize(source, snapshot);
        }

        public void FreezeForSceneLoad()
        {
            CancelPreview();
            EndPlacementGesture();
            ReleaseMouse();
        }

        public void BindStage(CoopMapAuthoring source, CoopWorld snapshot)
        {
            RestoreSources();
            authoring = source;
            initialWorld = snapshot.Copy();
            cam = source.roleCamera;
            HideSources();
            ResetWorld(false);
            focus = blocks[0].Bounds.Center;
            distance = Mathf.Max(8, blocks[0].Bounds.Size.magnitude * 1.8f);
        }

        public bool AcceptSceneWorld(CoopWorld world)
        {
            if (!ValidSnapshot(world))
                return false;
            ReceiveWorld(world);
            return true;
        }

        public void SceneReady()
        {
            notice = "Stage 준비 완료 · TCP 연결 유지";
        }

        public void RestoreSceneCommunication()
        {
            RestoreCommunication();
        }

        public void ReconnectSession()
        {
            StartJoin();
        }
    }
}
