using UnityEngine;

/// <summary>
/// Abre el portal oficial del Mapa de la Red del Metro CDMX en el navegador del dispositivo.
/// </summary>
public class MetroExternalLink : MonoBehaviour
{
    [Header("URL Oficial")]
    public string urlMapaMetro = "https://www.metro.cdmx.gob.mx/la-red/mapa-de-la-red";

    // Conectar al botón "Ver en Navegador"
    public void AbrirEnNavegador()
    {
        if (!string.IsNullOrEmpty(urlMapaMetro))
        {
            Application.OpenURL(urlMapaMetro);
        }
    }
}
