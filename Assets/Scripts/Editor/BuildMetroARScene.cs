using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

[InitializeOnLoad]
public static class BuildMetroARScene
{
    private const string ScenePath = "Assets/Scenes/EscenaAR_Metro.unity";
    private const string MapSpritePath = "Assets/Sprites/MapaMetroCDMX.png";
    private const string TargetTexPath = "Assets/Targets/TarjetaMetroMI.jpg";
    private const string VuforiaDefine = "VUFORIA_PRESENT";

    static BuildMetroARScene()
    {
        EditorApplication.delayCall += AutoInitialize;
    }

    private static void AutoInitialize()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        bool vuforiaInstalled = IsVuforiaInstalled();
        if (vuforiaInstalled)
        {
            EnsureVuforiaDefine(true);
        }

        if (!File.Exists(ScenePath))
        {
            BuildScene();
        }
        else if (vuforiaInstalled)
        {
            // If scene was built before Vuforia was imported, upgrade Main Camera -> ARCamera automatically
            UpgradeSceneCameraToVuforiaIfNeeded();
        }
    }

    [MenuItem("Practica AR/1. Construir o Reconstruir Escena Metro AR")]
    public static void BuildScene()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        ConfigureTextures();

        Sprite mapSprite = AssetDatabase.LoadAssetAtPath<Sprite>(MapSpritePath);
        Texture2D targetTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TargetTexPath);

        if (mapSprite == null)
            Debug.LogWarning("[BuildMetroARScene] No se encontró el sprite del mapa en " + MapSpritePath);
        if (targetTex == null)
            Debug.LogWarning("[BuildMetroARScene] No se encontró la imagen de la tarjeta en " + TargetTexPath);

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 1. Directional Light
        GameObject lightObj = new GameObject("Directional Light");
        Light dirLight = lightObj.AddComponent<Light>();
        dirLight.type = LightType.Directional;
        dirLight.intensity = 1.0f;
        dirLight.color = Color.white;
        lightObj.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // 2. ARCamera (o Main Camera temporal si aún no se importa Vuforia Engine)
        CreateCamera(out GameObject camObj);

        // 3. EventSystem
        GameObject eventObj = new GameObject("EventSystem");
        eventObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        eventObj.AddComponent<InputSystemUIInputModule>();
#else
        eventObj.AddComponent<StandaloneInputModule>();
#endif

        // 4. ImageTarget + Canvas_AR_Tarjeta (World Space)
        GameObject imageTargetObj = new GameObject("ImageTarget");
        imageTargetObj.transform.position = Vector3.zero;
        imageTargetObj.transform.rotation = Quaternion.identity;

        // Canvas_AR_Tarjeta (World Space)
        GameObject canvasARObj = new GameObject("Canvas_AR_Tarjeta");
        canvasARObj.transform.SetParent(imageTargetObj.transform, false);
        Canvas canvasAR = canvasARObj.AddComponent<Canvas>();
        canvasAR.renderMode = RenderMode.WorldSpace;
        canvasARObj.AddComponent<GraphicRaycaster>();

        RectTransform arRect = canvasARObj.GetComponent<RectTransform>();
        arRect.sizeDelta = new Vector2(1000f, 1050f);
        arRect.localRotation = Quaternion.Euler(90f, 0f, 0f);
        arRect.localScale = new Vector3(0.00011f, 0.00011f, 0.00011f);
        arRect.localPosition = new Vector3(0f, 0.002f, 0f);

        GameObject imgMapARObj = new GameObject("Img_MapaAR");
        imgMapARObj.transform.SetParent(canvasARObj.transform, false);
        Image imgMapAR = imgMapARObj.AddComponent<Image>();
        imgMapAR.sprite = mapSprite;
        imgMapAR.preserveAspect = true;
        imgMapAR.raycastTarget = false;
        RectTransform imgMapARRect = imgMapARObj.GetComponent<RectTransform>();
        imgMapARRect.anchorMin = Vector2.zero;
        imgMapARRect.anchorMax = Vector2.one;
        imgMapARRect.offsetMin = Vector2.zero;
        imgMapARRect.offsetMax = Vector2.zero;

        // 5. Canvas_HUD_Fijo (Screen Space - Overlay)
        GameObject canvasHUDObj = new GameObject("Canvas_HUD_Fijo");
        Canvas canvasHUD = canvasHUDObj.AddComponent<Canvas>();
        canvasHUD.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasHUDObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasHUDObj.AddComponent<GraphicRaycaster>();

        MetroExternalLink externalLink = canvasHUDObj.AddComponent<MetroExternalLink>();
        externalLink.urlMapaMetro = "https://www.metro.cdmx.gob.mx/la-red/mapa-de-la-red";

        // Aviso de escaneo
        GameObject avisoObj = CreatePanel("Aviso_Escaneo", canvasHUDObj.transform, new Color(0.08f, 0.10f, 0.14f, 0.80f));
        RectTransform avisoRect = avisoObj.GetComponent<RectTransform>();
        avisoRect.anchorMin = new Vector2(0.08f, 0.05f);
        avisoRect.anchorMax = new Vector2(0.92f, 0.13f);
        avisoRect.offsetMin = Vector2.zero;
        avisoRect.offsetMax = Vector2.zero;
        CreateText("Texto_Aviso", avisoObj.transform,
            "Apunta la cámara a tu Tarjeta MI\n(o presiona ESPACIO para probar el mapa fijo)",
            30, TextAnchor.MiddleCenter, Color.white);

        // Panel_MapaFijo (Desactivado al inicio)
        GameObject panelFijoObj = CreatePanel("Panel_MapaFijo", canvasHUDObj.transform, new Color(0.07f, 0.08f, 0.11f, 0.90f));
        RectTransform panelFijoRect = panelFijoObj.GetComponent<RectTransform>();
        panelFijoRect.anchorMin = Vector2.zero;
        panelFijoRect.anchorMax = Vector2.one;
        panelFijoRect.offsetMin = Vector2.zero;
        panelFijoRect.offsetMax = Vector2.zero;

        // Mascara_Mapa
        GameObject maskObj = CreatePanel("Mascara_Mapa", panelFijoObj.transform, new Color(1f, 1f, 1f, 1f));
        RectTransform maskRect = maskObj.GetComponent<RectTransform>();
        maskRect.anchorMin = new Vector2(0.03f, 0.13f);
        maskRect.anchorMax = new Vector2(0.97f, 0.97f);
        maskRect.offsetMin = Vector2.zero;
        maskRect.offsetMax = Vector2.zero;
        Mask mask = maskObj.AddComponent<Mask>();
        mask.showMaskGraphic = true;

        // Img_MapaInteractivo
        GameObject imgInterObj = new GameObject("Img_MapaInteractivo");
        imgInterObj.transform.SetParent(maskObj.transform, false);
        Image imgInter = imgInterObj.AddComponent<Image>();
        imgInter.sprite = mapSprite;
        imgInter.preserveAspect = true;
        imgInter.raycastTarget = true;
        RectTransform imgInterRect = imgInterObj.GetComponent<RectTransform>();
        imgInterRect.anchorMin = Vector2.zero;
        imgInterRect.anchorMax = Vector2.one;
        imgInterRect.offsetMin = Vector2.zero;
        imgInterRect.offsetMax = Vector2.zero;

        MetroMapZoomPan zoomPan = imgInterObj.AddComponent<MetroMapZoomPan>();
        zoomPan.areaContenedora = maskRect;

        // Panel_Controles (en la parte inferior)
        GameObject controlsObj = CreatePanel("Panel_Controles", panelFijoObj.transform, new Color(0.10f, 0.12f, 0.16f, 0.96f));
        RectTransform controlsRect = controlsObj.GetComponent<RectTransform>();
        controlsRect.anchorMin = new Vector2(0.03f, 0.02f);
        controlsRect.anchorMax = new Vector2(0.97f, 0.11f);
        controlsRect.offsetMin = Vector2.zero;
        controlsRect.offsetMax = Vector2.zero;

        HorizontalLayoutGroup hlg = controlsObj.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 14f;
        hlg.padding = new RectOffset(16, 16, 14, 14);
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;

        // 5 Botones del Plan Maestro
        Button btnZoomIn = CreateButton("Btn_ZoomIn", controlsObj.transform, "+", new Color(0.93f, 0.42f, 0.12f));
        Button btnZoomOut = CreateButton("Btn_ZoomOut", controlsObj.transform, "-", new Color(0.93f, 0.42f, 0.12f));
        Button btnReset = CreateButton("Btn_Reset", controlsObj.transform, "Reset", new Color(0.24f, 0.30f, 0.38f));
        Button btnWeb = CreateButton("Btn_Web", controlsObj.transform, "Ver en Navegador", new Color(0.12f, 0.48f, 0.72f));
        Button btnReescanear = CreateButton("Btn_Reescanear", controlsObj.transform, "Re-escanear", new Color(0.16f, 0.56f, 0.36f));

        // Conectar OnClick() de forma persistente en la escena
        UnityEventTools.AddPersistentListener(btnZoomIn.onClick, zoomPan.ZoomIn);
        UnityEventTools.AddPersistentListener(btnZoomOut.onClick, zoomPan.ZoomOut);
        UnityEventTools.AddPersistentListener(btnReset.onClick, zoomPan.ResetearVista);
        UnityEventTools.AddPersistentListener(btnWeb.onClick, externalLink.AbrirEnNavegador);

        // 6. Configurar MetroTargetController en ImageTarget
        MetroTargetController targetCtrl = imageTargetObj.AddComponent<MetroTargetController>();
        targetCtrl.mapaSobreTarjeta = canvasARObj;
        targetCtrl.panelMapaFijo = panelFijoObj;
        targetCtrl.controladorZoom = zoomPan;
        targetCtrl.avisoEscaneo = avisoObj;
        targetCtrl.crearTargetDesdeImagen = true;
        targetCtrl.imagenTarjeta = targetTex;
        targetCtrl.anchoTarjetaMetros = 0.069f;
        targetCtrl.nombreTarget = "TarjetaMetroMI";

        UnityEventTools.AddPersistentListener(btnReescanear.onClick, targetCtrl.VolverAEscanear);

        // Panel_MapaFijo desactivado al inicio
        panelFijoObj.SetActive(false);
        canvasARObj.SetActive(false);

        // Guardar escena y agregarla al Build Settings
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();

        Debug.Log("[BuildMetroARScene] Escena lista en " + ScenePath +
                  (IsVuforiaInstalled() ? " (con Vuforia ARCamera)" : " (importa Vuforia Engine .unitypackage para activar ARCamera)"));
    }

    [MenuItem("Practica AR/2. Configurar Android (IL2CPP + ARM64 + Permiso Camara)")]
    public static void ConfigureAndroidSettings()
    {
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.companyName = "ESCOM_IPN";
        PlayerSettings.productName = "MetroCDMX_AR";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.escom.metrocdmxar");
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });

        Debug.Log("[BuildMetroARScene] Android configurado: IL2CPP, ARM64, API 26+, OpenGLES3.");
    }

    private static void ConfigureTextures()
    {
        // Mapa del Metro: Sprite 4096 sin MipMaps para máxima nitidez
        TextureImporter mapImp = AssetImporter.GetAtPath(MapSpritePath) as TextureImporter;
        if (mapImp != null)
        {
            bool changed = false;
            if (mapImp.textureType != TextureImporterType.Sprite) { mapImp.textureType = TextureImporterType.Sprite; changed = true; }
            if (mapImp.maxTextureSize != 4096) { mapImp.maxTextureSize = 4096; changed = true; }
            if (mapImp.mipmapEnabled) { mapImp.mipmapEnabled = false; changed = true; }
            if (mapImp.textureCompression != TextureImporterCompression.CompressedHQ) { mapImp.textureCompression = TextureImporterCompression.CompressedHQ; changed = true; }
            if (changed) mapImp.SaveAndReimport();
        }

        // Imagen Tarjeta MI: Read/Write activado y sin compresión (requisito de Vuforia CreateImageTarget)
        TextureImporter tarImp = AssetImporter.GetAtPath(TargetTexPath) as TextureImporter;
        if (tarImp != null)
        {
            bool changed = false;
            if (tarImp.textureType != TextureImporterType.Default) { tarImp.textureType = TextureImporterType.Default; changed = true; }
            if (!tarImp.isReadable) { tarImp.isReadable = true; changed = true; }
            if (tarImp.maxTextureSize > 2048) { tarImp.maxTextureSize = 2048; changed = true; }
            if (tarImp.textureCompression != TextureImporterCompression.Uncompressed) { tarImp.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (changed) tarImp.SaveAndReimport();
        }
    }

    private static void CreateCamera(out GameObject camObj)
    {
        Type vuforiaBehavType = FindType("Vuforia.VuforiaBehaviour");
        Type vuforiaErrType = FindType("Vuforia.DefaultInitializationErrorHandler");

        camObj = new GameObject(vuforiaBehavType != null ? "ARCamera" : "Main Camera");
        camObj.tag = "MainCamera";
        Camera cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;
        camObj.AddComponent<AudioListener>();

        if (vuforiaBehavType != null)
        {
            camObj.AddComponent(vuforiaBehavType);
            if (vuforiaErrType != null)
                camObj.AddComponent(vuforiaErrType);
        }
    }

    private static void UpgradeSceneCameraToVuforiaIfNeeded()
    {
        Type vuforiaBehavType = FindType("Vuforia.VuforiaBehaviour");
        if (vuforiaBehavType == null) return;

        Scene active = SceneManager.GetActiveScene();
        if (active.path != ScenePath) return;

        if (UnityEngine.Object.FindFirstObjectByType(vuforiaBehavType) != null) return;

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.gameObject.name = "ARCamera";
            mainCam.gameObject.AddComponent(vuforiaBehavType);
            Type errType = FindType("Vuforia.DefaultInitializationErrorHandler");
            if (errType != null) mainCam.gameObject.AddComponent(errType);
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
            Debug.Log("[BuildMetroARScene] Main Camera actualizada automáticamente a Vuforia ARCamera.");
        }
    }

    private static bool IsVuforiaInstalled()
    {
        return FindType("Vuforia.VuforiaBehaviour") != null;
    }

    private static Type FindType(string fullName)
    {
        return AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(fullName, false))
            .FirstOrDefault(t => t != null);
    }

    private static void EnsureVuforiaDefine(bool enable)
    {
        NamedBuildTarget[] targets = { NamedBuildTarget.Standalone, NamedBuildTarget.Android };
        foreach (NamedBuildTarget target in targets)
        {
            string defines = PlayerSettings.GetScriptingDefineSymbols(target);
            var list = defines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            bool has = list.Contains(VuforiaDefine);
            if (enable && !has)
            {
                list.Add(VuforiaDefine);
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", list));
            }
            else if (!enable && has)
            {
                list.RemoveAll(d => d == VuforiaDefine);
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", list));
            }
        }
    }

    private static GameObject CreatePanel(string name, Transform parent, Color bgColor)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        Image img = obj.AddComponent<Image>();
        img.color = bgColor;
        return obj;
    }

    private static Text CreateText(string name, Transform parent, string content, int fontSize, TextAnchor align, Color color)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        Text txt = obj.AddComponent<Text>();
        txt.text = content;
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = fontSize;
        txt.alignment = align;
        txt.color = color;
        txt.raycastTarget = false;
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(8f, 4f);
        rt.offsetMax = new Vector2(-8f, -4f);
        return txt;
    }

    private static Button CreateButton(string name, Transform parent, string label, Color bgColor)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        Image img = obj.AddComponent<Image>();
        img.color = bgColor;
        Button btn = obj.AddComponent<Button>();
        btn.targetGraphic = img;
        CreateText("Text", obj.transform, label, 26, TextAnchor.MiddleCenter, Color.white);
        return btn;
    }
}
