using System.Collections;
using Lemons.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lemons.Tests
{
    /// <summary>Humo de M0: el componente de arranque se ejecuta en Play y saluda.</summary>
    public class BootSmokeTests
    {
        [UnityTest]
        public IEnumerator HelloLemonLogsOnStart()
        {
            LogAssert.Expect(LogType.Log, "[Lemons] Arranque correcto: Hola, limón");
            var go = new GameObject("HelloLemon");
            go.AddComponent<HelloLemon>();
            yield return null;
            yield return null;
            Object.Destroy(go);
            Assert.Pass();
        }
    }
}
