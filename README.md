# \# Simulador Batalla Aérea

# 

# Prototipo de combate aéreo 3D arcade-táctico desarrollado en \*\*Unity (URP)\*\* y \*\*C#\*\* para PC.

# 

# \## Arquitectura y Sistemas Principales

# \- \*\*Vuelo y Controles (`PlaneController`, `GameInput`, `FlightDeviceManager`, `CameraController`):\*\* Vuelo 3D con inercia, maniobra de retorno 180°, separación visual `BankPivot` y soporte calibrable (`F1`/`F2`) para \*\*Logitech Flight Yoke \& Throttle Quadrant\*\*.

# \- \*\*IA y Oleadas (`EnemyFighter`, `WaveManager`):\*\* Máquina de estados finitos (`Patrol`, `Pursue`, `Evade`, `BreakOff`) con coordinación de turnos de ataque (`HasAttackSlot`) y 3 oleadas progresivas.

# \- \*\*Armamento y Fijación (`WeaponManager`, `TargetLockSystem`, `HomingMissile`):\*\* Cañón con asistencia predictiva (\*lead\*), misiles con guiado proporcional, fijación de blancos y bengalas.

# \- \*\*HUD Táctico y Entorno (`HUDManager`, `MinimapManager`, `AirbaseZone`, `AtmosphereManager`, `AudioManager`):\*\* Radar rotatorio 360°, telemetría, reparación/recarga en pista a baja altitud, atmósfera procedural y audio sintetizado en tiempo real.

# 

# \## Cómo ejecutar el proyecto

# 1\. Clonar o descargar este repositorio.

# 2\. Abrir la carpeta del proyecto desde \*\*Unity Hub\*\* (Unity 6 / URP).

# 3\. Abrir la escena principal en `Assets/Scenes/` y presionar \*\*Play\*\*.

