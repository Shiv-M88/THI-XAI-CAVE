using UnityEngine;
using XaiCave.Core;

namespace XaiCave.Pedestrian
{
    // Position and view angles of the pedestrian.
    public struct PedestrianPose
    {
        public Vector3 Position;   // feet position in world space
        public float YawDegrees;   // body turn
        public float PitchDegrees; // head look up/down (camera only)
    }

    // Where the pedestrian's pose comes from. On desktop it's the keyboard/mouse
    // (DesktopInputDriver). In the CAVE you'd write a TrackingInputDriver that
    // returns the tracked head pose instead - nothing else would need to change,
    // because everything reads the pedestrian through PedestrianRig.
    public interface IPedestrianInputDriver
    {
        void Configure(ScenarioConfig scenario);
        PedestrianPose Step(in PedestrianPose current, float deltaTime);
    }
}
