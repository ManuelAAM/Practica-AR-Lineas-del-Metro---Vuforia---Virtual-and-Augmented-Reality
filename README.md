# Práctica de Realidad Aumentada (AR) — Mapa Interactivo del Metro CDMX

| Campo | Detalle |
| :--- | :--- |
| **Materia** | Computación Gráfica / Virtual and Augmented Reality |
| **Nombre** | Manuel Alejandro Aragón Martínez |
| **Grupo** | 7CV1 |

Aplicación de **Realidad Aumentada (AR)** desarrollada en **Unity + Vuforia Engine** para la materia de *Virtual and Augmented Reality / Computer Graphics II*. Al apuntar la cámara hacia la **Tarjeta de Movilidad Integrada (MI)** del Metro de la Ciudad de México, el mapa de la red aparece alineado sobre la tarjeta física y, al retirarla, transiciona automáticamente a una vista fija interactiva (**HUD**) en pantalla para explorarlo cómodamente.

---

## Herramientas Utilizadas

- **Motor:** Unity `6000.6.8f1` (plantilla 3D Built-in Render Pipeline)
- **SDK de Realidad Aumentada:** Vuforia Engine (`ARCamera`, *Instant Image Target*)
- **Entrada e Interfaz:** Unity New Input System (`EnhancedTouch`, `Mouse`, `Keyboard`) y `Unity UI (uGUI)`
- **Lenguaje:** C#

---

## Proceso de Desarrollo

1. **Preparación de recursos:**
   - Se integró el mapa de la red del Metro CDMX (`Assets/Sprites/MapaMetroCDMX.png`) en alta resolución (`3896 × 4093 px`, sin *MipMaps*) para mantener la nitidez de las estaciones al hacer zoom.
   - Se preparó la imagen de referencia de la Tarjeta MI (`Assets/Targets/TarjetaMetroMI.jpg`) con `Read/Write` habilitado y sin compresión para su reconocimiento en Vuforia.
2. **Arquitectura AR → HUD (Opción B):**
   - **`MetroTargetController.cs`**: detecta el estado del `ImageTarget` mediante `ObserverBehaviour.OnTargetStatusChanged`. Mientras la tarjeta está visible (`Status.TRACKED`), muestra `Canvas_AR_Tarjeta` (*World Space*) sobre ella; al retirarla, activa `Panel_MapaFijo` (*Screen Space - Overlay*).
   - **`MetroMapZoomPan.cs`**: permite hacer zoom (pellizco con dos dedos en móvil, rueda del ratón en PC y botones `+` / `-`), arrastre (*pan*) con límites dentro de `Mascara_Mapa` y reinicio de vista (`Reset`).
   - **`MetroExternalLink.cs`**: abre el portal oficial del Metro CDMX (`https://www.metro.cdmx.gob.mx/la-red/mapa-de-la-red`) en el navegador del dispositivo.
   - **`BuildMetroARScene.cs`**: script de editor que construye y enlaza automáticamente la escena `Assets/Scenes/EscenaAR_Metro.unity` y configura la `ARCamera` al importar Vuforia.

---

## Capturas de Pantalla y Funcionamiento

### 1. Escena y configuración de AR en Unity
![Escena de Realidad Aumentada configurada en Unity con Vuforia](docs/tarjeta_metro_AR_unity.png)
*Vista del proyecto en Unity con `ARCamera`, `ImageTarget`, el mapa sobre la tarjeta y el `Canvas_HUD_Fijo` configurados.*

### 2. Detección de la Tarjeta MI y mapa en World Space
![Mapa del Metro proyectado en Realidad Aumentada sobre la Tarjeta MI](docs/lineas_AR_sobre_tarjeta_metro.png)
*Al enfocar la Tarjeta de Movilidad Integrada con la cámara, el mapa de la red se superpone directamente sobre la tarjeta física.*

### 3. Modo HUD fijo e interactivo al retirar la tarjeta
![Mapa del Metro en vista HUD fija con controles de zoom y navegación](docs/lineas_AR_expandido.png)
*Al retirar la tarjeta de la cámara, el mapa permanece fijo en pantalla con botones de Zoom (`+` / `-`), `Reset`, `Ver en Navegador` y `Re-escanear`.*

### 4. Enlace al portal oficial del Metro CDMX
![Portal oficial del mapa de la red del Metro CDMX abierto en el navegador](docs/lineas_del_metro_navegador.png)
*Al presionar el botón **Ver en Navegador**, la aplicación abre la página oficial del STC Metro para consulta adicional.*

---

## Estructura Principal del Proyecto

```text
Practica AR Vuforia/
├── Assets/
│   ├── Scenes/EscenaAR_Metro.unity
│   ├── Scripts/
│   │   ├── MetroTargetController.cs
│   │   ├── MetroMapZoomPan.cs
│   │   ├── MetroExternalLink.cs
│   │   └── Editor/BuildMetroARScene.cs
│   ├── Sprites/MapaMetroCDMX.png
│   └── Targets/TarjetaMetroMI.jpg
├── docs/
├── Packages/manifest.json
└── ProjectSettings/
```
