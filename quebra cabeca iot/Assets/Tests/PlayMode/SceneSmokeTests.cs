using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace IoTLab.Tests
{
    /// <summary>
    /// Runs the real scene (SampleScene) in play mode, with Awake, Start and Update, to check that everything is wired:
    /// the scripts are attached, the lab is built and the interaction and validation work frame by frame.
    /// </summary>
    public class SceneSmokeTests
    {
        [TearDown]
        public void TearDown()
        {
            LabBootstrap.SimulatedVrEnabled = true;
        }

        private IEnumerator LoadScene()
        {
            // These tests check the plain screen mode (the flat interface). The Editor would otherwise turn on simulated VR.
            LabBootstrap.SimulatedVrEnabled = false;
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_BuildsTheLabAndEverySystemIsAttached()
        {
            yield return LoadScene();

            var spawner = Object.FindAnyObjectByType<ComponentSpawner>();
            Assert.IsNotNull(spawner, "ComponentSpawner is missing from the scene");
            Assert.IsTrue(spawner.HasSpawned);
            Assert.AreEqual(9, spawner.Context.Components.Count);
            Assert.AreEqual(8, spawner.Context.SnapPoints.Count);
            Assert.AreEqual(34, spawner.Context.ConnectionPoints.Count);
            Assert.AreEqual(5, spawner.CableControllers.Count);

            Camera camera = Camera.main;
            Assert.IsNotNull(camera);
            Assert.IsNotNull(camera.GetComponent<LabCameraController>());
            Assert.IsNotNull(camera.GetComponent<KeyboardMouseInput>());
            Assert.IsNotNull(camera.GetComponent<MousePointerInput>());
            var grabber = camera.GetComponent<ObjectGrabber>();
            Assert.IsNotNull(grabber);

            var environment = Object.FindAnyObjectByType<LabEnvironment>();
            Assert.IsTrue(environment.IsBuilt);
            Assert.IsTrue(environment.RoomBounds.Contains(camera.transform.position), "the camera starts outside the room");

            var ui = Object.FindAnyObjectByType<InterfaceManager>();
            Assert.IsNotNull(ui);
            Assert.IsNotNull(ui.Progress, "InterfaceManager did not start");
            Assert.IsNotNull(grabber.PointerBlocker, "the interface does not block clicks over its buttons");

            Assert.IsNotNull(Object.FindAnyObjectByType<LabLighting>().BenchSpot);
        }

        [UnityTest]
        public IEnumerator CarriedComponent_MovesFrameByFrame_AndSnapsIn()
        {
            yield return LoadScene();

            var spawner = Object.FindAnyObjectByType<ComponentSpawner>();
            ComponentBase led = spawner.Leds[0].GetComponent<ComponentBase>();
            SnapPoint slot = spawner.Context.SnapPoints.Find(s => s.Id == CircuitNames.LedSlot(LedColor.Red));
            Camera camera = Camera.main;
            Ray toSlot = new Ray(camera.transform.position, (slot.transform.position - camera.transform.position).normalized);

            // Frames are very short in batch mode, so wait by time and not by frame count.
            led.BeginCarry(toSlot);
            float end = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < end)
            {
                led.UpdateCarry(toSlot);
                yield return null;
            }
            led.EndCarry();
            yield return new WaitForSeconds(1.5f); // let the smoothing finish

            Assert.AreSame(slot, led.InstalledIn);
            Assert.Less(Vector3.Distance(slot.transform.position, led.transform.position), 0.001f);
            Assert.AreEqual(0f, Quaternion.Angle(slot.transform.rotation, led.transform.rotation), 1f);
        }

        [UnityTest]
        public IEnumerator Interface_ValidatesTheEmptyAssembly_AndStaysLocked()
        {
            yield return LoadScene();

            var ui = Object.FindAnyObjectByType<InterfaceManager>();
            var spawner = Object.FindAnyObjectByType<ComponentSpawner>();

            ValidationResult result = ui.ValidateAssembly();
            yield return null; // OnGUI runs and draws the panel

            Assert.IsFalse(result.IsValid);
            Assert.IsFalse(spawner.Context.Circuit.CanRunSimulation);
            Assert.AreEqual(result.Summary, ui.CurrentMessage);
            Assert.AreEqual(0, ui.Progress.DoneSteps);
        }

        [UnityTest]
        public IEnumerator Cable_FollowsTheComponentItIsPluggedInto_EveryFrame()
        {
            yield return LoadScene();

            var spawner = Object.FindAnyObjectByType<ComponentSpawner>();
            Camera camera = Camera.main;
            CableController cable = spawner.CableControllers[2];
            Transform pin = spawner.Esp32.GetPin("GPIO25");

            CablePlug plug = cable.GetPlug(CableEnd.A);
            plug.BeginCarry(new Ray(camera.transform.position, (plug.transform.position - camera.transform.position).normalized));
            plug.UpdateCarry(new Ray(camera.transform.position, (pin.position - camera.transform.position).normalized));
            plug.EndCarry();
            Assert.IsTrue(cable.IsConnected(CableEnd.A));

            spawner.Esp32.transform.position += new Vector3(0.1f, 0f, 0.05f);
            yield return null; // LateUpdate redraws the cable

            Assert.Less(Vector3.Distance(pin.position, cable.Model.TipA.position), 1e-4f);
        }
    }
}
