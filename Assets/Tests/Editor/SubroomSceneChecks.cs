using System;
using UnityEngine;
using KoiGame.Subrooms;

namespace KoiGame.Tests
{
    public static class SubroomSceneChecks
    {
        private static void Expect(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

        public static string Run()
        {
            if (!Application.isPlaying) return "Run checks in play mode.";
            var controller = UnityEngine.Object.FindAnyObjectByType<SubroomController>();
            Expect(controller != null, "scene controller missing");
            Expect(controller.ActiveRoom != null, "main room reference missing");
            var mainDoor = GameObject.Find("MainDoorway").GetComponent<SubroomTrigger>();
            var subDoor = GameObject.Find("SubroomDoorway").GetComponent<SubroomTrigger>();
            Expect(mainDoor.DestinationRoom != null && subDoor.DestinationRoom != null, "paired room reference missing");
            Expect(mainDoor.ArrivalTrigger == subDoor && subDoor.ArrivalTrigger == mainDoor, "paired arrival triggers missing");
            Expect(controller.ActiveRoom.CameraCenter != null, "camera center reference missing");
            Expect(UnityEngine.Resources.FindObjectsOfTypeAll<KoiGame.UI.SubroomPromptHUD>().Length > 0, "prompt missing");
            var waterfall = GameObject.Find("Waterfall");
            var shaderPause = waterfall.GetComponent<SubroomShaderPauseParticipant>();
            Expect(shaderPause != null, "waterfall shader pause participant missing");
            var renderer = waterfall.GetComponent<SpriteRenderer>();
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            shaderPause.SetPaused(true);
            renderer.GetPropertyBlock(block);
            Expect(block.GetVector("_RippleSpeed") == Vector4.zero, "waterfall shader speed did not pause");
            shaderPause.SetPaused(false);
            return "SubroomSceneChecks: passed";
        }
    }
}
