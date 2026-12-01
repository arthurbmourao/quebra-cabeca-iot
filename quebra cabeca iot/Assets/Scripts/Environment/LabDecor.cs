using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IoTLab
{
    /// <summary>
    /// Furnishes the lab so that it looks like a room and not an empty box: ceiling with light panels, grid on the floor
    /// and a rug, windows, a door, a whiteboard, cabinets, shelves, a second desk with a computer, a stool, a plant,
    /// posters and small objects. Everything is made in code from boxes, cylinders and spheres, like the components.
    ///
    /// Rules for everything made here:
    /// - No colliders. Pointing at a component must never be blocked by decoration. Only the room and the bench have them.
    /// - Large furniture is added to the blocked volumes, so the camera cannot walk through it.
    /// - Only large pieces cast shadows, and the ceiling casts none, so the sun still reaches the bench.
    /// Each wall is built in its own frame: the origin is on the floor at the middle of the wall, +Z points into the room
    /// and +Y is up. Seen from inside the room, local +X is to the left.
    /// </summary>
    public static class LabDecor
    {
        public const string RootName = "Decor";

        /// <param name="parent">The geometry root of the environment.</param>
        /// <param name="room">Inner volume of the room.</param>
        /// <param name="blocked">The camera cannot enter these volumes. Furniture is added to this list.</param>
        public static void Build(Transform parent, Bounds room, List<Bounds> blocked)
        {
            new Builder(parent, room, blocked).BuildAll();
        }

        private sealed class Builder
        {
            private readonly Transform decor;
            private readonly Bounds room;
            private readonly List<Bounds> blocked;
            private readonly float left, right, front, back, height;
            private readonly System.Random random = new System.Random(11);

            // Palette. MaterialFactory shares one material per color, so this costs a handful of materials.
            private readonly Material white = MaterialFactory.Get(new Color(0.93f, 0.94f, 0.95f), 0f, 0.35f);
            private readonly Material ceilingMat = MaterialFactory.Get(new Color(0.9f, 0.91f, 0.92f), 0f, 0.1f);
            private readonly Material steel = MaterialFactory.Get(new Color(0.62f, 0.66f, 0.7f), 0.5f, 0.5f);
            private readonly Material darkSteel = MaterialFactory.Get(new Color(0.22f, 0.25f, 0.29f), 0.4f, 0.4f);
            private readonly Material black = MaterialFactory.Get(new Color(0.08f, 0.09f, 0.1f), 0f, 0.3f);
            private readonly Material blue = MaterialFactory.Get(new Color(0.2f, 0.38f, 0.62f), 0.2f, 0.45f);
            private readonly Material lightBlue = MaterialFactory.Get(new Color(0.3f, 0.5f, 0.76f), 0.2f, 0.45f);
            private readonly Material wood = MaterialFactory.Get(new Color(0.5f, 0.34f, 0.2f), 0f, 0.3f);
            private readonly Material lightWood = MaterialFactory.Get(new Color(0.72f, 0.56f, 0.36f), 0f, 0.3f);
            private readonly Material cardboard = MaterialFactory.Get(new Color(0.65f, 0.5f, 0.32f), 0f, 0.1f);
            private readonly Material cork = MaterialFactory.Get(new Color(0.7f, 0.5f, 0.3f), 0f, 0.05f);
            private readonly Material red = MaterialFactory.Get(new Color(0.78f, 0.12f, 0.1f), 0f, 0.4f);
            private readonly Material yellow = MaterialFactory.Get(new Color(0.95f, 0.78f, 0.1f), 0f, 0.4f);
            private readonly Material green = MaterialFactory.Get(new Color(0.15f, 0.6f, 0.25f), 0f, 0.4f);
            private readonly Material orange = MaterialFactory.Get(new Color(0.95f, 0.5f, 0.1f), 0f, 0.4f);
            private readonly Material terracotta = MaterialFactory.Get(new Color(0.72f, 0.38f, 0.24f), 0f, 0.2f);
            private readonly Material leaf = MaterialFactory.Get(new Color(0.2f, 0.5f, 0.2f), 0f, 0.3f);
            private readonly Material soil = MaterialFactory.Get(new Color(0.18f, 0.12f, 0.08f), 0f, 0.1f);
            private readonly Material rug = MaterialFactory.Get(new Color(0.14f, 0.2f, 0.33f), 0f, 0.05f);
            private readonly Material rugBorder = MaterialFactory.Get(new Color(0.24f, 0.32f, 0.46f), 0f, 0.05f);
            private readonly Material gridLine = MaterialFactory.Get(new Color(0.25f, 0.26f, 0.28f), 0f, 0.3f);
            private readonly Material glowWhite = MaterialFactory.GetGlowing(new Color(1f, 0.98f, 0.92f), 1.3f);
            private readonly Material glowSky = MaterialFactory.GetGlowing(new Color(0.62f, 0.8f, 0.97f), 0.7f);
            private readonly Material glowExit = MaterialFactory.GetGlowing(new Color(0.1f, 0.8f, 0.3f), 1.2f);
            private readonly Material glowScreen = MaterialFactory.GetGlowing(new Color(0.1f, 0.25f, 0.5f), 0.6f);

            private readonly Material[] binColors;

            public Builder(Transform parent, Bounds roomBounds, List<Bounds> blockedVolumes)
            {
                room = roomBounds;
                blocked = blockedVolumes;
                left = room.min.x;
                right = room.max.x;
                front = room.min.z;
                back = room.max.z;
                height = room.max.y;

                decor = new GameObject(RootName).transform;
                decor.SetParent(parent, false);
                binColors = new[] { blue, red, green, yellow, orange, white, cardboard, cardboard };
            }

            public void BuildAll()
            {
                Ceiling();
                Floor();
                BackWall();
                LeftWall();
                RightWall();
                FrontWall();
                Stool();
                SetShadows();
            }

            // ---------- Ceiling and floor ----------

            private void Ceiling()
            {
                var ceiling = Box(decor, "Ceiling", room.center.x, height + 0.025f, room.center.z, room.size.x + 0.2f, 0.05f, room.size.z + 0.2f, ceilingMat);
                ceiling.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

                // Four light panels in a frame. They glow, but light comes from the lab lighting.
                int index = 0;
                foreach (float z in new[] { -1.0f, 1.0f })
                {
                    foreach (float x in new[] { -1.3f, 1.3f })
                    {
                        Box(decor, "LightFrame_" + index, x, height - 0.01f, z, 1.28f, 0.02f, 0.3f, white);
                        Box(decor, "LightPanel_" + index, x, height - 0.025f, z, 1.2f, 0.01f, 0.22f, glowWhite);
                        index++;
                    }
                }

                // Smoke detector.
                Cyl(decor, "SmokeDetector", 0f, height - 0.02f, front + 1.0f, 0.06f, 0.04f, white);
            }

            private void Floor()
            {
                // Tile joints every meter.
                for (float x = Mathf.Ceil(left + 0.1f); x < right - 0.1f; x += 1f)
                    Box(decor, "TileJoint_X", x, 0.0015f, room.center.z, 0.012f, 0.003f, room.size.z, gridLine);
                for (float z = Mathf.Ceil(front + 0.1f); z < back - 0.1f; z += 1f)
                    Box(decor, "TileJoint_Z", room.center.x, 0.0015f, z, room.size.x, 0.003f, 0.012f, gridLine);

                // Rug under the bench.
                Box(decor, "Rug", 0f, 0.004f, 0f, 3.6f, 0.008f, 2.4f, rugBorder);
                Box(decor, "RugCenter", 0f, 0.005f, 0f, 3.3f, 0.008f, 2.1f, rug);
            }

            // ---------- Back wall (behind the bench) ----------

            private void BackWall()
            {
                Transform w = Frame("Wall_Back_Decor", 0f, back, 180f);

                // Tall locker in the corner.
                Box(w, "Locker", 3.05f, 1.0f, 0.3f, 0.8f, 2.0f, 0.6f, blue);
                for (int i = 0; i < 2; i++)
                {
                    float x = 3.05f + (i == 0 ? -0.19f : 0.19f);
                    Box(w, "LockerDoor_" + i, x, 1.0f, 0.605f, 0.37f, 1.9f, 0.015f, lightBlue);
                    Box(w, "LockerHandle_" + i, x + (i == 0 ? 0.13f : -0.13f), 1.0f, 0.62f, 0.02f, 0.16f, 0.02f, steel);
                    for (int s = 0; s < 4; s++) Box(w, "LockerVent", x, 1.7f + s * 0.04f, 0.615f, 0.22f, 0.012f, 0.005f, darkSteel);
                }
                Block(w, 3.05f, 1.0f, 0.3f, 0.8f, 2.0f, 0.6f);

                // Whiteboard with a sketch of the traffic light.
                Box(w, "WhiteboardFrame", 1.6f, 1.55f, 0.03f, 2.0f, 1.1f, 0.03f, darkSteel);
                Box(w, "Whiteboard", 1.6f, 1.55f, 0.05f, 1.92f, 1.02f, 0.012f, white);
                Box(w, "WhiteboardTray", 1.6f, 0.98f, 0.07f, 1.6f, 0.03f, 0.08f, darkSteel);
                Box(w, "Marker_0", 2.0f, 1.005f, 0.08f, 0.1f, 0.02f, 0.02f, red);
                Box(w, "Marker_1", 1.85f, 1.005f, 0.08f, 0.1f, 0.02f, 0.02f, blue);
                Box(w, "Marker_2", 1.7f, 1.005f, 0.08f, 0.1f, 0.02f, 0.02f, green);
                Label(w, "WhiteboardTitle", 1.45f, 1.9f, 0.065f, "SEMÁFORO COM ESP32", 0.1f, new Color(0.1f, 0.15f, 0.35f));
                Box(w, "SketchEsp32", 1.0f, 1.5f, 0.062f, 0.36f, 0.2f, 0.01f, blue);
                Label(w, "SketchEsp32Text", 1.0f, 1.5f, 0.07f, "ESP32", 0.06f, Color.white);
                float[] lineY = { 1.62f, 1.5f, 1.38f };
                Material[] lineColors = { red, yellow, green };
                for (int i = 0; i < 3; i++)
                    Box(w, "SketchWire_" + i, 1.635f, lineY[i], 0.062f, 0.91f, 0.012f, 0.004f, lineColors[i]);
                Box(w, "SketchLight", 2.2f, 1.55f, 0.064f, 0.22f, 0.62f, 0.008f, black);
                for (int i = 0; i < 3; i++) Disc(w, "SketchLamp_" + i, 2.2f, 1.75f - i * 0.2f, 0.072f, 0.07f, 0.008f, lineColors[i]);

                // Wall clock.
                Disc(w, "ClockRim", 0f, 2.45f, 0.025f, 0.18f, 0.03f, darkSteel);
                Disc(w, "ClockFace", 0f, 2.45f, 0.042f, 0.16f, 0.01f, white);
                Hand(w, "ClockHour", 0f, 2.45f, 0.055f, 0.08f, 300f, 0.012f);
                Hand(w, "ClockMinute", 0f, 2.45f, 0.06f, 0.12f, 60f, 0.008f);
                for (int i = 0; i < 12; i++)
                    Hand(w, "ClockTick", 0f, 2.45f, 0.05f, 0.015f, i * 30f, 0.006f, radius: 0.14f);

                // Counter with drawers, and tools on top.
                const float counterX = -1.9f;
                Box(w, "Counter", counterX, 0.42f, 0.3f, 2.8f, 0.84f, 0.58f, steel);
                Box(w, "CounterTop", counterX, 0.86f, 0.31f, 2.86f, 0.04f, 0.62f, darkSteel);
                for (int c = 0; c < 4; c++)
                {
                    float x = counterX + (c - 1.5f) * 0.7f;
                    for (int r = 0; r < 2; r++)
                    {
                        float y = r == 0 ? 0.62f : 0.25f;
                        Box(w, "Drawer", x, y, 0.59f, 0.66f, 0.3f, 0.015f, c % 2 == 0 ? steel : darkSteel);
                        Box(w, "DrawerHandle", x, y + 0.08f, 0.605f, 0.2f, 0.02f, 0.02f, black);
                    }
                }
                // As tall as the room: the shelves above the counter must not be flown through either.
                Block(w, counterX, height * 0.5f, 0.3f, 2.86f, height, 0.62f);

                Box(w, "PartsTray", -3.0f, 0.91f, 0.3f, 0.5f, 0.06f, 0.3f, white);
                Material[] partColors = { red, green, blue, yellow };
                for (int i = 0; i < 4; i++) Box(w, "PartsBin", -3.15f + i * 0.1f, 0.945f, 0.3f, 0.08f, 0.03f, 0.22f, partColors[i]);
                Box(w, "Multimeter", -2.3f, 0.99f, 0.3f, 0.1f, 0.2f, 0.04f, yellow);
                Box(w, "MultimeterScreen", -2.3f, 1.04f, 0.32f, 0.07f, 0.05f, 0.004f, black);
                Cyl(w, "MultimeterDial", -2.3f, 0.97f, 0.32f, 0.02f, 0.006f, black).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Cyl(w, "CableSpool", -1.6f, 0.94f, 0.3f, 0.09f, 0.12f, orange);
                Cyl(w, "CableSpoolCore", -1.6f, 0.94f, 0.3f, 0.04f, 0.14f, wood);
                Box(w, "SolderingStation", -1.0f, 0.91f, 0.3f, 0.18f, 0.06f, 0.14f, black);
                Cyl(w, "SolderingStand", -0.95f, 0.98f, 0.3f, 0.015f, 0.14f, steel);

                // Wall shelves above the counter.
                Box(w, "ShelfBack", counterX, 1.8f, 0.008f, 2.8f, 1.0f, 0.015f, wood);
                Box(w, "ShelfSide_0", counterX - 1.39f, 1.8f, 0.14f, 0.03f, 1.0f, 0.28f, lightWood);
                Box(w, "ShelfSide_1", counterX + 1.39f, 1.8f, 0.14f, 0.03f, 1.0f, 0.28f, lightWood);
                foreach (float y in new[] { 1.4f, 1.8f, 2.2f })
                {
                    Box(w, "ShelfBoard", counterX, y, 0.14f, 2.78f, 0.03f, 0.28f, lightWood);
                    FillShelf(w, counterX - 1.3f, counterX + 1.3f, y + 0.015f, 0.14f, 0.22f);
                }
            }

            // ---------- Left wall (windows) ----------

            private void LeftWall()
            {
                Transform w = Frame("Wall_Left_Decor", left, 0f, 90f);

                foreach (float x in new[] { 1.2f, -1.0f })
                {
                    Window(w, x);
                    // Radiator under the window.
                    Box(w, "Radiator", x, 0.5f, 0.05f, 1.1f, 0.5f, 0.08f, white);
                    for (int i = 0; i < 7; i++) Box(w, "RadiatorFin", x - 0.45f + i * 0.15f, 0.5f, 0.092f, 0.025f, 0.44f, 0.01f, steel);
                }

                // Warning sign between the windows.
                var border = Box(w, "WarningSignBorder", 0.1f, 1.8f, 0.006f, 0.34f, 0.34f, 0.01f, black);
                border.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var diamond = Box(w, "WarningSign", 0.1f, 1.8f, 0.012f, 0.3f, 0.3f, 0.01f, yellow);
                diamond.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                Label(w, "WarningSignText", 0.1f, 1.8f, 0.02f, "!", 0.16f, Color.black);

                // First aid box.
                Box(w, "FirstAid", -2.0f, 1.5f, 0.04f, 0.3f, 0.22f, 0.08f, white);
                Box(w, "FirstAidCrossV", -2.0f, 1.5f, 0.085f, 0.04f, 0.14f, 0.005f, red);
                Box(w, "FirstAidCrossH", -2.0f, 1.5f, 0.085f, 0.14f, 0.04f, 0.005f, red);

                // Plant in the corner.
                Cyl(w, "PlantPot", 2.6f, 0.15f, 0.35f, 0.16f, 0.3f, terracotta);
                Cyl(w, "PlantSoil", 2.6f, 0.295f, 0.35f, 0.14f, 0.02f, soil);
                Vector3[] leaves =
                {
                    new Vector3(0f, 0.55f, 0f), new Vector3(0.1f, 0.7f, 0.05f), new Vector3(-0.1f, 0.68f, -0.04f),
                    new Vector3(0.04f, 0.88f, -0.05f), new Vector3(-0.07f, 0.9f, 0.07f), new Vector3(0.1f, 0.5f, -0.08f)
                };
                for (int i = 0; i < leaves.Length; i++)
                    Ball(w, "PlantLeaves_" + i, 2.6f + leaves[i].x, leaves[i].y, 0.35f + leaves[i].z, 0.1f + 0.02f * (i % 3), leaf);
                Block(w, 2.6f, 0.5f, 0.35f, 0.42f, 1.0f, 0.42f);
            }

            private void Window(Transform w, float x)
            {
                const float width = 1.3f, windowHeight = 1.2f, centerY = 1.7f;
                Box(w, "WindowPane", x, centerY, 0.012f, width - 0.1f, windowHeight - 0.1f, 0.01f, glowSky);
                Box(w, "WindowFrame_Top", x, centerY + windowHeight * 0.5f, 0.02f, width, 0.06f, 0.04f, white);
                Box(w, "WindowFrame_Bottom", x, centerY - windowHeight * 0.5f, 0.02f, width, 0.06f, 0.04f, white);
                Box(w, "WindowFrame_Left", x - width * 0.5f + 0.03f, centerY, 0.02f, 0.06f, windowHeight, 0.04f, white);
                Box(w, "WindowFrame_Right", x + width * 0.5f - 0.03f, centerY, 0.02f, 0.06f, windowHeight, 0.04f, white);
                Box(w, "WindowBar_V", x, centerY, 0.02f, 0.04f, windowHeight - 0.06f, 0.03f, white);
                Box(w, "WindowBar_H", x, centerY, 0.02f, width - 0.06f, 0.04f, 0.03f, white);
                Box(w, "WindowSill", x, centerY - windowHeight * 0.5f - 0.03f, 0.07f, width + 0.2f, 0.04f, 0.14f, white);
            }

            // ---------- Right wall (door and computer desk) ----------

            private void RightWall()
            {
                Transform w = Frame("Wall_Right_Decor", right, 0f, -90f);

                // Door.
                const float doorX = -1.15f;
                Box(w, "DoorPanel", doorX, 1.05f, 0.03f, 0.92f, 2.1f, 0.04f, lightWood);
                Box(w, "DoorFrame_Left", doorX - 0.5f, 1.08f, 0.03f, 0.07f, 2.16f, 0.05f, darkSteel);
                Box(w, "DoorFrame_Right", doorX + 0.5f, 1.08f, 0.03f, 0.07f, 2.16f, 0.05f, darkSteel);
                Box(w, "DoorFrame_Top", doorX, 2.14f, 0.03f, 1.07f, 0.07f, 0.05f, darkSteel);
                Box(w, "DoorWindow", doorX, 1.65f, 0.052f, 0.34f, 0.5f, 0.006f, glowSky);
                Box(w, "DoorHandle", doorX + 0.34f, 1.0f, 0.08f, 0.14f, 0.025f, 0.03f, steel);
                Box(w, "DoorHandleBase", doorX + 0.38f, 1.0f, 0.062f, 0.05f, 0.05f, 0.015f, steel);
                Box(w, "ExitSign", doorX, 2.4f, 0.04f, 0.44f, 0.15f, 0.04f, glowExit);
                Label(w, "ExitSignText", doorX, 2.4f, 0.065f, "SAÍDA", 0.07f, Color.white);

                // Fire extinguisher.
                Box(w, "ExtinguisherBracket", -2.3f, 1.0f, 0.03f, 0.18f, 0.05f, 0.05f, steel);
                Cyl(w, "Extinguisher", -2.3f, 0.95f, 0.1f, 0.075f, 0.45f, red);
                Cyl(w, "ExtinguisherNeck", -2.3f, 1.2f, 0.1f, 0.03f, 0.06f, black);
                Box(w, "ExtinguisherHead", -2.3f, 1.25f, 0.1f, 0.1f, 0.03f, 0.04f, black);
                Box(w, "ExtinguisherLabel", -2.3f, 0.95f, 0.176f, 0.08f, 0.16f, 0.004f, white);

                // Desk with computer.
                const float deskX = 0.8f;
                Box(w, "DeskTop", deskX, 0.75f, 0.35f, 2.0f, 0.04f, 0.7f, lightWood);
                Box(w, "DeskSide_0", deskX - 0.97f, 0.365f, 0.35f, 0.03f, 0.73f, 0.66f, steel);
                Box(w, "DeskSide_1", deskX + 0.97f, 0.365f, 0.35f, 0.03f, 0.73f, 0.66f, steel);
                Box(w, "DeskBackPanel", deskX, 0.55f, 0.03f, 1.94f, 0.4f, 0.015f, steel);
                Block(w, deskX, 0.4f, 0.35f, 2.0f, 0.8f, 0.7f);

                Box(w, "MonitorBase", deskX, 0.775f, 0.3f, 0.22f, 0.015f, 0.16f, black);
                Box(w, "MonitorNeck", deskX, 0.87f, 0.28f, 0.04f, 0.18f, 0.03f, black);
                Box(w, "MonitorBody", deskX, 1.1f, 0.28f, 0.62f, 0.38f, 0.03f, black);
                Box(w, "MonitorScreen", deskX, 1.1f, 0.2955f, 0.57f, 0.33f, 0.004f, glowScreen);
                Material[] code = { green, yellow, white, lightBlue, orange };
                for (int i = 0; i < 6; i++)
                    Box(w, "CodeLine", deskX + 0.22f - (0.04f * (i % 3)) - 0.12f, 1.22f - i * 0.045f, 0.299f, 0.2f + 0.05f * (i % 3), 0.012f, 0.002f, code[i % code.Length]);
                Box(w, "Keyboard", deskX, 0.775f, 0.52f, 0.42f, 0.02f, 0.14f, darkSteel);
                Box(w, "Mouse", deskX - 0.35f, 0.78f, 0.5f, 0.06f, 0.025f, 0.1f, black);
                Box(w, "Notebook", deskX + 0.6f, 0.77f, 0.45f, 0.2f, 0.015f, 0.28f, white);

                // Office chair.
                Cyl(w, "ChairBase", deskX, 0.06f, 1.05f, 0.24f, 0.03f, black);
                Cyl(w, "ChairPole", deskX, 0.28f, 1.05f, 0.025f, 0.45f, darkSteel);
                Cyl(w, "ChairSeat", deskX, 0.5f, 1.05f, 0.22f, 0.06f, blue);
                Box(w, "ChairBack", deskX, 0.82f, 1.26f, 0.4f, 0.4f, 0.05f, blue);
                Block(w, deskX, 0.5f, 1.05f, 0.5f, 1.0f, 0.5f);

                // Cork board with notes.
                Box(w, "CorkFrame", 2.0f, 1.7f, 0.02f, 1.1f, 0.74f, 0.03f, wood);
                Box(w, "CorkBoard", 2.0f, 1.7f, 0.03f, 1.04f, 0.68f, 0.015f, cork);
                Material[] noteColors = { yellow, white, lightBlue, orange, green };
                for (int i = 0; i < 8; i++)
                {
                    float x = 2.0f - 0.4f + (i % 4) * 0.26f + (float)(random.NextDouble() - 0.5) * 0.04f;
                    float y = 1.7f + (i < 4 ? 0.14f : -0.14f);
                    Box(w, "Note", x, y, 0.042f, 0.12f, 0.12f, 0.004f, noteColors[i % noteColors.Length]);
                }
            }

            // ---------- Front wall (behind the camera at the start) ----------

            private void FrontWall()
            {
                Transform w = Frame("Wall_Front_Decor", 0f, front, 0f);

                // Open steel rack with boxes.
                const float rackX = -1.5f;
                foreach (float dx in new[] { -0.98f, 0.98f })
                    foreach (float dz in new[] { 0.03f, 0.37f })
                        Box(w, "RackPost", rackX + dx, 0.95f, dz, 0.04f, 1.9f, 0.04f, darkSteel);
                foreach (float y in new[] { 0.3f, 0.8f, 1.3f, 1.8f })
                {
                    Box(w, "RackShelf", rackX, y, 0.2f, 2.0f, 0.03f, 0.4f, steel);
                    FillShelf(w, rackX - 0.92f, rackX + 0.92f, y + 0.015f, 0.2f, 0.3f);
                }
                Block(w, rackX, 0.95f, 0.2f, 2.0f, 1.9f, 0.4f);

                // ESP32 poster.
                Box(w, "PosterFrame", 1.6f, 1.7f, 0.012f, 0.86f, 1.06f, 0.012f, darkSteel);
                Box(w, "Poster", 1.6f, 1.7f, 0.02f, 0.8f, 1.0f, 0.01f, lightBlue);
                Label(w, "PosterTitle", 1.6f, 2.05f, 0.03f, "ESP32", 0.12f, Color.white);
                Box(w, "PosterBoard", 1.6f, 1.6f, 0.028f, 0.3f, 0.6f, 0.01f, green);
                Box(w, "PosterModule", 1.6f, 1.78f, 0.034f, 0.2f, 0.18f, 0.012f, steel);
                Material gold = MaterialFactory.Get(new Color(0.85f, 0.7f, 0.25f), 0.8f, 0.5f);
                for (int i = 0; i < 8; i++)
                {
                    Box(w, "PosterPin", 1.6f - 0.16f, 1.38f + i * 0.058f, 0.034f, 0.04f, 0.02f, 0.006f, gold);
                    Box(w, "PosterPin", 1.6f + 0.16f, 1.38f + i * 0.058f, 0.034f, 0.04f, 0.02f, 0.006f, gold);
                }

                // Bin and a stack of cardboard boxes.
                Cyl(w, "Bin", -3.05f, 0.2f, 0.25f, 0.15f, 0.4f, darkSteel);
                Cyl(w, "BinRim", -3.05f, 0.4f, 0.25f, 0.16f, 0.015f, black);
                Block(w, -3.05f, 0.25f, 0.25f, 0.34f, 0.5f, 0.34f);

                Box(w, "CardboardBox_0", 2.8f, 0.175f, 0.25f, 0.5f, 0.35f, 0.4f, cardboard);
                var second = Box(w, "CardboardBox_1", 2.78f, 0.5f, 0.25f, 0.4f, 0.3f, 0.35f, cardboard);
                second.transform.localRotation = Quaternion.Euler(0f, 8f, 0f);
                Box(w, "CardboardBox_2", 2.95f, 0.125f, 0.7f, 0.35f, 0.25f, 0.3f, cardboard);
                Block(w, 2.85f, 0.35f, 0.45f, 0.65f, 0.7f, 0.8f);
            }

            // ---------- Stool next to the bench ----------

            private void Stool()
            {
                var stool = new GameObject("Stool").transform;
                stool.SetParent(decor, false);
                stool.localPosition = new Vector3(0.9f, 0f, -1.0f);

                Cyl(stool, "StoolSeat", 0f, 0.62f, 0f, 0.17f, 0.05f, wood);
                foreach (Vector2 leg in new[] { new Vector2(0.1f, 0.1f), new Vector2(-0.1f, 0.1f), new Vector2(0.1f, -0.1f), new Vector2(-0.1f, -0.1f) })
                    Cyl(stool, "StoolLeg", leg.x, 0.3f, leg.y, 0.012f, 0.6f, darkSteel);
                Cyl(stool, "StoolRing", 0f, 0.25f, 0f, 0.14f, 0.012f, darkSteel);
                blocked.Add(new Bounds(stool.TransformPoint(new Vector3(0f, 0.35f, 0f)), new Vector3(0.36f, 0.7f, 0.36f)));
            }

            // ---------- Shadows ----------

            // Free-standing furniture that is big enough for its shadow to be noticed. Everything else casts none:
            // small items would only add draw calls to the shadow pass, and ceiling panels, floor joints and wall
            // decoration would put odd patches of shadow on the floor and walls.
            private static readonly string[] ShadowCasters =
            {
                "Locker", "Counter", "RackPost", "RackShelf", "Desk", "Chair", "Plant", "Cardboard", "Stool", "Bin"
            };

            private void SetShadows()
            {
                foreach (MeshRenderer renderer in decor.GetComponentsInChildren<MeshRenderer>())
                {
                    if (renderer.GetComponent<TextMesh>() != null) continue;

                    bool casts = false;
                    foreach (string prefix in ShadowCasters)
                    {
                        if (renderer.name.StartsWith(prefix)) { casts = true; break; }
                    }
                    renderer.shadowCastingMode = casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
                }
            }

            // ---------- Shelf contents ----------

            /// <summary>Puts storage boxes in a row on a shelf, from one end to the other, left to right in local X.</summary>
            private void FillShelf(Transform parent, float fromX, float toX, float baseY, float z, float maxDepth)
            {
                float x = fromX;
                while (x < toX - 0.12f)
                {
                    float width = Mathf.Min(0.14f + (float)random.NextDouble() * 0.16f, toX - x);
                    float itemHeight = 0.1f + (float)random.NextDouble() * 0.12f;
                    float depth = 0.12f + (float)random.NextDouble() * (maxDepth - 0.12f);
                    Material material = binColors[random.Next(binColors.Length)];
                    Box(parent, "ShelfItem", x + width * 0.5f, baseY + itemHeight * 0.5f, z, width, itemHeight, depth, material);
                    x += width + 0.03f;
                }
            }

            // ---------- Primitives ----------

            private Transform Frame(string name, float x, float z, float yaw)
            {
                var t = new GameObject(name).transform;
                t.SetParent(decor, false);
                t.localPosition = new Vector3(x, 0f, z);
                t.localRotation = Quaternion.Euler(0f, yaw, 0f);
                return t;
            }

            private static GameObject Box(Transform parent, string name, float x, float y, float z, float w, float h, float d, Material material)
            {
                return ProceduralShapes.Box(name, parent, new Vector3(x, y, z), new Vector3(w, h, d), material);
            }

            private static GameObject Cyl(Transform parent, string name, float x, float y, float z, float radius, float h, Material material)
            {
                return ProceduralShapes.Cylinder(name, parent, new Vector3(x, y, z), radius, h, material);
            }

            private static GameObject Ball(Transform parent, string name, float x, float y, float z, float radius, Material material)
            {
                return ProceduralShapes.Sphere(name, parent, new Vector3(x, y, z), radius, material);
            }

            /// <summary>A flat round disc whose face looks along the local +Z axis (into the room, on a wall frame).</summary>
            private static GameObject Disc(Transform parent, string name, float x, float y, float z, float radius, float thickness, Material material)
            {
                GameObject disc = ProceduralShapes.Cylinder(name, parent, new Vector3(x, y, z), radius, thickness, material);
                disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                return disc;
            }

            /// <summary>A clock hand. The angle is clockwise as the viewer in the room sees it (0 is up).</summary>
            private static void Hand(Transform parent, string name, float cx, float cy, float z, float length, float angle,
                float thickness, float radius = 0f)
            {
                float rad = angle * Mathf.Deg2Rad;
                // Local +X is to the left of the viewer, so the sine is negated.
                var direction = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
                Vector2 center = new Vector2(cx, cy) + direction * (radius > 0f ? radius : length * 0.5f);
                var hand = ProceduralShapes.Box(name, parent, new Vector3(center.x, center.y, z), new Vector3(thickness, length, 0.004f),
                    MaterialFactory.Get(new Color(0.08f, 0.09f, 0.1f), 0f, 0.3f));
                // Euler Z turns the +Y axis of the box toward (-sin, cos), the same direction computed above.
                hand.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            }

            /// <summary>A text on a wall, readable from inside the room. Text meshes cast no shadow.</summary>
            private static void Label(Transform parent, string name, float x, float y, float z, string text, float size, Color color)
            {
                TextMesh label = ProceduralLabel.Create(name, parent, new Vector3(x, y, z), text, size, color, TextAnchor.MiddleCenter, flat: false);
                // The text front is its -Z side. On a wall frame the room is on +Z, so it is turned around.
                label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            /// <summary>Adds furniture, given in the local space of a wall frame, to the volumes the camera cannot enter.</summary>
            private void Block(Transform frame, float x, float y, float z, float width, float blockHeight, float depth)
            {
                bool turned = Mathf.RoundToInt(Mathf.Abs(frame.localEulerAngles.y) / 90f) % 2 == 1;
                Vector3 size = turned ? new Vector3(depth, blockHeight, width) : new Vector3(width, blockHeight, depth);
                blocked.Add(new Bounds(frame.TransformPoint(new Vector3(x, y, z)), size));
            }
        }
    }
}
