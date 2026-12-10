using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
#endif

/// <summary>
/// Gestiona el zoom (pellizco táctil con 2 dedos, botones +/- y rueda del ratón)
/// y el arrastre (pan) con límites para no perder el mapa del Metro CDMX.
/// Compatible tanto con el New Input System como con el sistema clásico.
/// </summary>
public class MetroMapZoomPan : MonoBehaviour, IDragHandler, IScrollHandler
{
    [Header("Configuración de Zoom")]
    public float zoomMinimo = 1.0f;
    public float zoomMaximo = 4.0f;
    public float pasoZoomBoton = 0.5f;
    public float sensibilidadPellizco = 0.005f;
    public float sensibilidadRueda = 0.25f;

    [Header("Límites de Arrastre (Pan)")]
    [Tooltip("Área contenedora (Mascara_Mapa) para evitar que el mapa se salga")]
    public RectTransform areaContenedora;

    private RectTransform mapaRect;
    private Vector3 escalaInicial = Vector3.one;
    private Vector2 posicionInicial = Vector2.zero;

    void Awake()
    {
        mapaRect = GetComponent<RectTransform>();
        escalaInicial = Vector3.one;
        posicionInicial = mapaRect.anchoredPosition;
    }

#if ENABLE_INPUT_SYSTEM
    void OnEnable()
    {
        if (!EnhancedTouchSupport.enabled)
            EnhancedTouchSupport.Enable();
    }
#endif

    void Update()
    {
        // Zoom táctil con dos dedos (Pinch-to-Zoom) en celular
#if ENABLE_INPUT_SYSTEM
        if (Touch.activeTouches.Count == 2)
        {
            var dedo0 = Touch.activeTouches[0];
            var dedo1 = Touch.activeTouches[1];

            Vector2 posAnterior0 = dedo0.screenPosition - dedo0.delta;
            Vector2 posAnterior1 = dedo1.screenPosition - dedo1.delta;

            float distanciaAnterior = (posAnterior0 - posAnterior1).magnitude;
            float distanciaActual = (dedo0.screenPosition - dedo1.screenPosition).magnitude;

            float diferencia = distanciaActual - distanciaAnterior;
            AplicarZoom(diferencia * sensibilidadPellizco);
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.touchCount == 2)
        {
            UnityEngine.Touch dedo0 = Input.GetTouch(0);
            UnityEngine.Touch dedo1 = Input.GetTouch(1);

            Vector2 posAnterior0 = dedo0.position - dedo0.deltaPosition;
            Vector2 posAnterior1 = dedo1.position - dedo1.deltaPosition;

            float distanciaAnterior = (posAnterior0 - posAnterior1).magnitude;
            float distanciaActual = (dedo0.position - dedo1.position).magnitude;

            float diferencia = distanciaActual - distanciaAnterior;
            AplicarZoom(diferencia * sensibilidadPellizco);
        }
#endif
    }

    // Zoom con rueda del ratón (útil para pruebas en PC)
    public void OnScroll(PointerEventData eventData)
    {
        AplicarZoom(eventData.scrollDelta.y * sensibilidadRueda);
    }

    // Arrastre con un dedo o clic izquierdo del ratón
    public void OnDrag(PointerEventData eventData)
    {
#if ENABLE_INPUT_SYSTEM
        if (Touch.activeTouches.Count > 1) return;
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.touchCount > 1) return;
#endif
        mapaRect.anchoredPosition += eventData.delta;
        LimitarPosicion();
    }

    // Conectar al botón "+"
    public void ZoomIn()
    {
        AplicarZoom(pasoZoomBoton);
    }

    // Conectar al botón "-"
    public void ZoomOut()
    {
        AplicarZoom(-pasoZoomBoton);
    }

    // Conectar al botón "Reset"
    public void ResetearVista()
    {
        if (mapaRect == null) mapaRect = GetComponent<RectTransform>();
        mapaRect.localScale = escalaInicial;
        mapaRect.anchoredPosition = posicionInicial;
    }

    private void AplicarZoom(float incremento)
    {
        if (mapaRect == null) mapaRect = GetComponent<RectTransform>();
        float nuevaEscala = Mathf.Clamp(mapaRect.localScale.x + incremento, zoomMinimo, zoomMaximo);
        mapaRect.localScale = new Vector3(nuevaEscala, nuevaEscala, 1f);
        LimitarPosicion();
    }

    private void LimitarPosicion()
    {
        if (areaContenedora == null || mapaRect == null) return;

        float escala = mapaRect.localScale.x;
        float maxX = Mathf.Max(0f, (mapaRect.rect.width * escala - areaContenedora.rect.width) * 0.5f);
        float maxY = Mathf.Max(0f, (mapaRect.rect.height * escala - areaContenedora.rect.height) * 0.5f);

        Vector2 pos = mapaRect.anchoredPosition;
        pos.x = Mathf.Clamp(pos.x, -maxX, maxX);
        pos.y = Mathf.Clamp(pos.y, -maxY, maxY);
        mapaRect.anchoredPosition = pos;
    }
}
