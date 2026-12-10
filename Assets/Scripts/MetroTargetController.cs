using System.Collections;
using UnityEngine;
#if VUFORIA_PRESENT
using Vuforia;
#endif
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Controla el reconocimiento de la Tarjeta MI y la transición AR (World Space) -> HUD (Screen Space).
/// - Si este GameObject ya tiene un ImageTargetBehaviour (ruta "base de datos" del plan), lo usa directo.
/// - Si no, crea un Image Target instantáneo a partir de la textura "imagenTarjeta" (no requiere Target Manager).
/// </summary>
public class MetroTargetController : MonoBehaviour
{
    [Header("Referencias de Interfaz")]
    [Tooltip("El Canvas en World Space que se dibuja sobre la tarjeta (Canvas_AR_Tarjeta)")]
    public GameObject mapaSobreTarjeta;

    [Tooltip("El Panel dentro del Canvas HUD que se queda fijo en pantalla (Panel_MapaFijo)")]
    public GameObject panelMapaFijo;

    [Tooltip("Referencia al script de zoom para reiniciar la vista al abrir (Img_MapaInteractivo)")]
    public MetroMapZoomPan controladorZoom;

    [Tooltip("Aviso 'Apunta la cámara a tu Tarjeta MI' (opcional)")]
    public GameObject avisoEscaneo;

    [Header("Image Target instantáneo (sin base de datos)")]
    public bool crearTargetDesdeImagen = true;
    [Tooltip("Foto de la Tarjeta MI (Read/Write activado, sin compresión)")]
    public Texture2D imagenTarjeta;
    [Tooltip("Ancho físico REAL de la zona de la tarjeta que aparece en la imagen (metros). Tarjeta completa = 0.0856")]
    public float anchoTarjetaMetros = 0.069f;
    public string nombreTarget = "TarjetaMetroMI";

    [Header("Mapa sobre la tarjeta")]
    [Tooltip("Qué tan grande se ve el mapa respecto al ancho de la tarjeta")]
    public float escalaMapaSobreTarjeta = 1.6f;
    [Tooltip("Segundos sin ver la tarjeta antes de pasar al modo fijo (evita parpadeos)")]
    public float esperaAntesDeModoFijo = 0.6f;

    [Header("Pruebas")]
    [Tooltip("Barra espaciadora = pasar al mapa fijo (útil para probar sin tarjeta / sin Vuforia)")]
    public bool permitirSimulacionTeclado = true;

    private bool tarjetaDetectadaPreviamente = false;
    private bool modoFijoActivo = false;
    private bool tarjetaVisible = false;
    private Coroutine rutinaPerdida;

#if VUFORIA_PRESENT
    private ObserverBehaviour observerBehaviour;

    void Awake()
    {
        observerBehaviour = GetComponent<ObserverBehaviour>();
        if (observerBehaviour != null)
            observerBehaviour.OnTargetStatusChanged += OnTargetStatusChanged;
    }

    void OnDestroy()
    {
        if (observerBehaviour != null)
            observerBehaviour.OnTargetStatusChanged -= OnTargetStatusChanged;
        if (VuforiaApplication.Instance != null)
            VuforiaApplication.Instance.OnVuforiaStarted -= CrearTargetInstantaneo;
    }

    private void CrearTargetInstantaneo()
    {
        VuforiaApplication.Instance.OnVuforiaStarted -= CrearTargetInstantaneo;
        if (observerBehaviour != null || imagenTarjeta == null) return;

        ImageTargetBehaviour itb = VuforiaBehaviour.Instance.ObserverFactory.CreateImageTarget(
            imagenTarjeta, anchoTarjetaMetros, nombreTarget);

        if (itb == null)
        {
            Debug.LogError("[MetroAR] No se pudo crear el Image Target. Revisa que la imagen tenga Read/Write activado.");
            return;
        }

        observerBehaviour = itb;
        observerBehaviour.OnTargetStatusChanged += OnTargetStatusChanged;

        // El mapa AR pasa a ser hijo del target para seguir su posición en el mundo
        if (mapaSobreTarjeta != null)
            mapaSobreTarjeta.transform.SetParent(itb.transform, false);

        Debug.Log("[MetroAR] Image Target '" + nombreTarget + "' creado. Apunta la cámara a la tarjeta.");
    }

    private void OnTargetStatusChanged(ObserverBehaviour behaviour, TargetStatus targetStatus)
    {
        // Solo TRACKED cuenta como "tarjeta a la vista" (EXTENDED_TRACKED significa que ya la retiraste)
        bool estaVisible = targetStatus.Status == Status.TRACKED;
        if (estaVisible) AlDetectarTarjeta();
        else AlPerderTarjeta();
    }
#endif

    void Start()
    {
        // Estado inicial: todo oculto esperando la tarjeta
        if (mapaSobreTarjeta != null) mapaSobreTarjeta.SetActive(false);
        if (panelMapaFijo != null) panelMapaFijo.SetActive(false);
        if (avisoEscaneo != null) avisoEscaneo.SetActive(true);

#if VUFORIA_PRESENT
        if (observerBehaviour == null && crearTargetDesdeImagen && imagenTarjeta != null)
        {
            if (VuforiaApplication.Instance.IsRunning) CrearTargetInstantaneo();
            else VuforiaApplication.Instance.OnVuforiaStarted += CrearTargetInstantaneo;
        }
#else
        Debug.LogWarning("[MetroAR] Vuforia Engine no está instalado todavía. Presiona ESPACIO para probar el mapa fijo.");
#endif
    }

    void Update()
    {
        if (permitirSimulacionTeclado && EspacioPresionado() && !modoFijoActivo)
        {
            tarjetaDetectadaPreviamente = true;
            ActivarModoFijo();
        }
    }

    private void AlDetectarTarjeta()
    {
        tarjetaVisible = true;
        if (rutinaPerdida != null) { StopCoroutine(rutinaPerdida); rutinaPerdida = null; }

        // Si ya estamos viendo el mapa fijo en pantalla, no interrumpimos al usuario
        if (modoFijoActivo) return;

        tarjetaDetectadaPreviamente = true;
        if (avisoEscaneo != null) avisoEscaneo.SetActive(false);
        if (mapaSobreTarjeta != null)
        {
            mapaSobreTarjeta.SetActive(true);
            AjustarMapaATarjeta();
        }
    }

    private void AlPerderTarjeta()
    {
        tarjetaVisible = false;
        // Si la tarjeta ya había sido detectada y el usuario la retira -> modo fijo interactivo
        if (tarjetaDetectadaPreviamente && !modoFijoActivo && rutinaPerdida == null)
            rutinaPerdida = StartCoroutine(EsperarYActivarModoFijo());
    }

    private IEnumerator EsperarYActivarModoFijo()
    {
        yield return new WaitForSeconds(esperaAntesDeModoFijo);
        rutinaPerdida = null;
        if (!tarjetaVisible && !modoFijoActivo) ActivarModoFijo();
    }

    /// <summary>Escala el Canvas World Space para que el mapa mida "escalaMapaSobreTarjeta" veces el ancho de la tarjeta.</summary>
    private void AjustarMapaATarjeta()
    {
        RectTransform rt = mapaSobreTarjeta.GetComponent<RectTransform>();
        Transform padre = mapaSobreTarjeta.transform.parent;
        if (rt == null || padre == null || rt.rect.width <= 0f) return;

        float anchoMundoDeseado = anchoTarjetaMetros * escalaMapaSobreTarjeta;
        float escalaPadre = Mathf.Max(padre.lossyScale.x, 0.000001f);
        float s = anchoMundoDeseado / (rt.rect.width * escalaPadre);

        rt.localScale = new Vector3(s, s, s);
        rt.localRotation = Quaternion.Euler(90f, 0f, 0f);           // Acostado sobre la tarjeta
        rt.localPosition = new Vector3(0f, 0.002f / escalaPadre, 0f); // 2 mm arriba para evitar parpadeo
    }

    public void ActivarModoFijo()
    {
        modoFijoActivo = true;
        if (mapaSobreTarjeta != null) mapaSobreTarjeta.SetActive(false);
        if (avisoEscaneo != null) avisoEscaneo.SetActive(false);
        if (panelMapaFijo != null) panelMapaFijo.SetActive(true);
        if (controladorZoom != null) controladorZoom.ResetearVista();
    }

    // Conectar este método al botón "Re-escanear"
    public void VolverAEscanear()
    {
        modoFijoActivo = false;
        tarjetaDetectadaPreviamente = false;
        if (panelMapaFijo != null) panelMapaFijo.SetActive(false);
        if (avisoEscaneo != null) avisoEscaneo.SetActive(true);
        // Si la tarjeta sigue frente a la cámara, vuelve a mostrarse sobre ella
        if (mapaSobreTarjeta != null) mapaSobreTarjeta.SetActive(false);
        if (tarjetaVisible) AlDetectarTarjeta();
    }

    private static bool EspacioPresionado()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Space);
#else
        return false;
#endif
    }
}
