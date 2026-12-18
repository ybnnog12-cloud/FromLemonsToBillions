# Compilar y probar

## Requisitos
- Unity 6.3 LTS (`6000.3.31f1`) instalado en `~/Unity/Hub/Editor/6000.3.31f1`, con módulos Windows, Mac (Mono) y Linux.
- Licencia Unity Personal activa (`unity license` debe mostrar "Unity Personal").

## Comandos
- Tests (EditMode y PlayMode, en batchmode): `scripts/test.sh` (o `scripts/test.sh EditMode`). Resultados en `Logs/tests/`.
- Build: `scripts/build.sh Windows` (también `Linux` o `Mac`). Sale en `Builds/<plataforma>/`.
- Regenerar escenas y assets generados: menú `Lemons/Build/Regenerar todo`, o en batchmode
  `-executeMethod Lemons.Editor.Builders.BuildAll.RegenerateAll` (textos EN/ES, escena `Boot` y escena `Villalimon`).
- El juego arranca en `Assets/Scenes/Villalimon.unity`. Los textos viajan como contenido de Addressables: `BuildAll` los construye antes de cada build.
- Capturas sin pantalla (para revisar el aspecto): con `Xvfb :99` en marcha, `DISPLAY=:99 Unity -batchmode -force-glcore -quit -projectPath . -executeMethod Lemons.Editor.Tools.SceneShots.Take`. Salen en `Logs/shots/`.

## Inicio de sesión en Unity en esta máquina (Linux Mint)
Unity Hub 4.0.3 se queda en "iniciando sesión" en esta máquina. Causas encontradas el 2026-12-18:
1. El llavero GNOME anuncia una colección `login` que no existe; la CLI de Unity se queda esperándolo al guardar la sesión.
2. Unity Hub se niega a usar el "auth broker" de la CLI porque no puede verificar su firma en Linux.

Lo que funciona (con la CLI 1.4.0 o superior):
```bash
DBUS_SESSION_BUS_ADDRESS=unix:path=/nonexistent UNITY_NO_AUTH_BROKER=1 unity auth login --insecure-storage
DBUS_SESSION_BUS_ADDRESS=unix:path=/nonexistent UNITY_NO_AUTH_BROKER=1 unity license activate --personal --accept-eula
```
El navegador pide "Allow Login Request": hay que pulsarlo. La sesión queda en `~/.local/share/unity-keyring` (sin cifrar).
La licencia ya activada la usa el editor en batchmode sin necesidad de Unity Hub.

## En la máquina en la nube (desde 2026-12-18)
```bash
curl -fsSL https://unity.com/install.sh | bash
unity install 6000.3.31f1 -m windows-mono --accept-eula --yes
unity terms accept 6000.3.31f1 --yes
UNITY_NO_AUTH_BROKER=1 unity auth login --insecure-storage   # la persona abre el enlace y pulsa "Allow Login Request"
UNITY_NO_AUTH_BROKER=1 unity license activate --personal --accept-eula
```
Después, `scripts/test.sh`, `scripts/build.sh Windows` y `scripts/build.sh Linux` funcionan igual. Para comprobar la build de Linux sin pantalla:
`Builds/Linux/FromLemonsToBillions.x86_64 -batchmode -nographics -logFile player.log` y buscar "Arranque correcto" en `player.log`.
