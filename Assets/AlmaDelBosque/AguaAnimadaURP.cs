using UnityEngine;

namespace AlmaDelBosque
{
    public class AguaAnimadaURP : MonoBehaviour
    {
        public Vector2 scrollSpeed = new Vector2(0.035f, 0.018f);
        private Renderer rend;
        private Material mat;

        private void Start()
        {
            rend = GetComponent<Renderer>();
            if (rend != null)
                mat = rend.material;
        }

        private void Update()
        {
            if (mat == null) return;
            Vector2 off = scrollSpeed * Time.time;
            if (mat.HasProperty("_BumpMap"))
                mat.SetTextureOffset("_BumpMap", off);
            if (mat.HasProperty("_BaseMap"))
                mat.SetTextureOffset("_BaseMap", off * 0.5f);
        }
    }
}
