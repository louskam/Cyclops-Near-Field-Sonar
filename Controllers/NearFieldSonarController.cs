using System;
using System.Collections;
using UnityEngine;
using CyclopsNearFieldSonar.Core;

namespace CyclopsNearFieldSonar
{
    public class NearFieldSonarController : MonoBehaviour
    {
        private Options _cfg;

        private Transform _sonarRoot;     // "SonarMap_Small"

        // Loď (nezávislá větev)
        private Transform _shipRotator;
        private GameObject _shipClone;

        // Terrain controller
        private Component _terrainLike;   // VehicleInterface_* (neznámý typ)
        private Transform _holder;        // hologramHolder (pivot/fade + follow)
        private Material _mapMaterial;    // materialInstance (pro fade)

        // Kořen našeho hologramu (NF_Hologram)
        private GameObject _holoRoot;

        // Naše uzly pod holderem: osový systém -> posun -> rotace -> zoom
        private Transform _axesRoot;      // posun + OSY MODELU
        private Transform _offsetNode;    // posun v osách modelu
        private Transform _rotateRoot;    // interní rotace mapy
        private Transform _scaleRoot;     // zoom mapy
        private Transform _geoRoot;       // adoptovaná render geometrie
        private Transform _miniPivot;     // pivot původního mini-modelu

        // Noise sphere (jen posun dopředu)
        private Transform _noiseSphere;
        private Vector3 _noiseBaseLocalPos;
        private bool _noiseSphereEnabled = true;

        // Stav sliderů
        private float _mapYawUserDeg;                     // Map Rotation (uživatelský slider, interně s biasem)
        private Vector3 _mapOffset = DEFAULT_MAP_OFFSET;  // Offset X/Y/Z (ve směru os lodi)
        private float _mapScale;                          // základní zoom
        private float _effectiveMapScale;                 // zoom po aplikaci sonar zoomu

        // sonar boost stav
        private bool _sonarBoostActive;      // true = sonar je zapnutý (z Harmony patchů)
        private bool _useSonarTuning = true; // toggle z Options
        private float _sonarZoomMult = 1f;   // slider 0.5–1 (Sonar Zoom)

        // fixní kalibrovaný offset mapy
        private static readonly Vector3 DEFAULT_MAP_OFFSET = new Vector3(-0.04f, 0.07f, -0.48f);

        private const float INTERNAL_YAW_OFFSET_DEG = 121f;
        // 0° na slideru → interně -121°, aby to mířilo dopředu
        private const float ROT_ZERO_BIAS_DEG = -INTERNAL_YAW_OFFSET_DEG;

        // Referenční scale, při kterém jsi ladil offsety
        private const float OFFSET_REFERENCE_SCALE = 2.00f;

        // Poměr loď : mapa
        private const float SHIP_TO_MAP_SCALE_RATIO = 2.00f;


        // Posun noise koule dopředu v lokálním prostoru
        private static readonly Vector3 NOISE_LOCAL_OFFSET = new Vector3(0f, 0f, -0.0011f);

        private readonly string[] _fadeKeys =
            { "_FadeRadius", "_Fade", "_Radius", "_SonarFadeRadius", "_FadeRange", "_RangeFade" };

        private void Start()
        {
            _cfg = Plugin.Config;
            StartCoroutine(InitRoutine());
        }

        private IEnumerator InitRoutine()
        {
            // 1) Kořen
            _sonarRoot = transform.Find("SonarMap_Small");
            if (!_sonarRoot)
            {
                Plugin.Log.LogWarning("SonarMap_Small not found on Cyclops.");
                yield break;
            }

            // 2) Base vypneme – toggle to případně vrátí
            HoloUtils.SetActiveChild(_sonarRoot, "Base", false);

            // 3) Seaglide interface prefab
            GameObject prefab = null;
            float t0 = Time.realtimeSinceStartup;
            while (prefab == null && Time.realtimeSinceStartup - t0 < 8f)
            {
                prefab = HoloResolver.ResolveInterfacePrefabOnce();
                if (prefab == null) yield return null;
            }
            if (prefab == null)
            {
                Plugin.Log.LogError("Failed to resolve Seaglide interfacePrefab within timeout.");
                yield break;
            }

            // 4) Instancuj do SonarRoot
            var holo = Instantiate(prefab, _sonarRoot, false);
            holo.name = "NF_Hologram";
            _holoRoot = holo;

            // 5) Najdi terrain-like + holder + materialInstance
            foreach (var c in holo.GetComponentsInChildren<Component>(true))
            {
                if (!c) continue;
                var t = c.GetType();
                var fHolder = t.GetField("hologramHolder",
                                         System.Reflection.BindingFlags.Instance |
                                         System.Reflection.BindingFlags.Public |
                                         System.Reflection.BindingFlags.NonPublic);
                if (fHolder == null || !typeof(Transform).IsAssignableFrom(fHolder.FieldType))
                    continue;

                _terrainLike = c;
                _holder = (Transform)fHolder.GetValue(c);
                if (!_holder) _holder = holo.transform;

                var fMat = t.GetField("materialInstance",
                                      System.Reflection.BindingFlags.Instance |
                                      System.Reflection.BindingFlags.Public |
                                      System.Reflection.BindingFlags.NonPublic);
                if (fMat != null && typeof(Material).IsAssignableFrom(fMat.FieldType))
                    _mapMaterial = (Material)fMat.GetValue(c);

                break;
            }
            if (!_terrainLike || !_holder)
            {
                Plugin.Log.LogError("Terrain-like component or hologramHolder not found – abort.");
                yield break;
            }

            // 6) Ať engine drží pivot u ponorky (follow on)
            HoloUtils.TrySetField(_terrainLike, "active", true);
            HoloUtils.CallMethod(_terrainLike, "EnableMap");
            HoloUtils.TrySetField(_terrainLike, "updatePosition", true);

            // 6a) Najdi pivot původního mini-modelu
            var mini = _sonarRoot.Find("CyclopsMini");
            if (mini)
            {
                _miniPivot = mini;
            }

            // 6b) Noise sphere – vanilla objekt "NoiseRange/SphereMesh"
            var noiseSphereTf = _sonarRoot.Find("NoiseRange/SphereMesh");
            if (noiseSphereTf != null)
            {
                _noiseSphere = noiseSphereTf;
                _noiseBaseLocalPos = _noiseSphere.localPosition;
            }

            // 6c) Nastav počáteční pivot holderu
            UpdateHolderPivot();
            _holder.rotation = _sonarRoot.rotation;
            _holder.localScale = Vector3.one;

            // 7) Naše větev pod holderem: Axes → Scale → Offset → Rotate
            _axesRoot = new GameObject("NF_Axes").transform;
            _axesRoot.SetParent(_holder, false);
            _axesRoot.localPosition = Vector3.zero;
            _axesRoot.localRotation = Quaternion.identity;

            _scaleRoot = new GameObject("NF_Scale").transform;
            _scaleRoot.SetParent(_axesRoot, false);
            _scaleRoot.localPosition = Vector3.zero;
            _scaleRoot.localRotation = Quaternion.identity;
            _scaleRoot.localScale = Vector3.one;

            _offsetNode = new GameObject("NF_Offset").transform;
            _offsetNode.SetParent(_scaleRoot, false);
            _offsetNode.localPosition = Vector3.zero;
            _offsetNode.localRotation = Quaternion.identity;

            _rotateRoot = new GameObject("NF_Rotate").transform;
            _rotateRoot.SetParent(_offsetNode, false);
            _rotateRoot.localPosition = Vector3.zero;
            _rotateRoot.localRotation = Quaternion.identity;

            AdoptGeometryIntoScaleRoot(); // adoptuj render geometrii pod NF_* uzly

            // 8) Loď – samostatný rotátor pod SonarRoot
            _shipRotator = new GameObject("NF_ShipRotator").transform;
            _shipRotator.SetParent(_sonarRoot, false);
            _shipClone = ShipRig.SetupShip(transform, _sonarRoot, _shipRotator);

            // sjednotit pivot lodi a mapy
            UpdateHolderPivot();

            // 9) Eventy
            BindConfigEvents(true);

            // 10) Načti stavy z konfigu
            if (_cfg != null)
            {
                _mapYawUserDeg = _cfg.RotationDeg + ROT_ZERO_BIAS_DEG;

                // Offset necháme fixní z DEFAULT_MAP_OFFSET
                _mapOffset = DEFAULT_MAP_OFFSET;

                _mapScale = Mathf.Max(0.0001f, _cfg.InternalScale);
                _effectiveMapScale = _mapScale;

                // Noise + sonar tuning
                _noiseSphereEnabled = _cfg.ShowNoiseSphere;
                _useSonarTuning = _cfg.UseSonarTuning;
                _sonarZoomMult = _cfg.SonarZoomMult;

                if (_shipClone != null)
                {
                    float shipScale = _effectiveMapScale * SHIP_TO_MAP_SCALE_RATIO;
                    _shipClone.transform.localScale = Vector3.one * shipScale;
                }
            }
            else
            {
                _mapOffset = DEFAULT_MAP_OFFSET;
            }

            // 11) Počkej 1 frame a doraz fade (kvůli shader initu)
            yield return null;
            if (_cfg != null)
                ApplyFade(_cfg.FadeRadius);

            // 12) EmitAll – ať se to zkonzistentní s UI
            _cfg?.EmitAll();

            // Pojistka pro případ, že by v configu bylo 0
            if (_cfg != null && _scaleRoot && _cfg.InternalScale <= 0.0001f)
                _scaleRoot.localScale = Vector3.one * 3.0f;

            yield return null;
            if (_cfg != null)
                ApplyFade(_cfg.FadeRadius > 0f ? _cfg.FadeRadius : 1.0f);

            // 13) Aplikuj počáteční stav togglu (Enabled)
            HandleEnabledChanged(_cfg == null || _cfg.Enabled);
        }

        public void SetSonarBoost(bool active)
        {
            _sonarBoostActive = active;
        }

        /// <summary>
        /// Nastaví pivot mapy i lodi na střed původního mini-modelu.
        /// (Volá se jen v initu, ne každý frame.)
        /// </summary>
        private void UpdateHolderPivot()
        {
            if (_holder == null) return;

            Vector3 pivotPos;
            if (_miniPivot)
                pivotPos = _miniPivot.position;
            else
                pivotPos = _holder.position;

            _holder.position = pivotPos;

            if (_shipRotator != null)
                _shipRotator.position = pivotPos;
        }

        private void AdoptGeometryIntoScaleRoot()
        {
            if (_terrainLike == null || _holder == null || _scaleRoot == null)
                return;

            Transform found = null;
            var t = _terrainLike.GetType();
            var fObj = t.GetField("hologramObject",
                                  System.Reflection.BindingFlags.Instance |
                                  System.Reflection.BindingFlags.Public |
                                  System.Reflection.BindingFlags.NonPublic);
            if (fObj != null && typeof(GameObject).IsAssignableFrom(fObj.FieldType))
            {
                var go = (GameObject)fObj.GetValue(_terrainLike);
                if (go) found = go.transform;
            }

            // Fallback: libovolné renderující dítě holderu (ne naše NF_* uzly)
            if (!found)
            {
                for (int i = 0; i < _holder.childCount; i++)
                {
                    var ch = _holder.GetChild(i);
                    if (!ch) continue;
                    if (ch == _axesRoot || ch == _rotateRoot || ch == _scaleRoot || ch == _offsetNode) continue;
                    if (ch.name.StartsWith("NF_", StringComparison.Ordinal)) continue;
                    if (ch.GetComponentInChildren<MeshRenderer>(true) != null ||
                        ch.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
                    {
                        found = ch;
                        break;
                    }
                }
            }

            if (!found) return;

            var targetParent = _rotateRoot ? _rotateRoot : _offsetNode;

            if (found.parent != targetParent)
            {
                var wpos = found.position;
                var wrot = found.rotation;
                found.SetParent(targetParent, true);
                found.position = wpos;
                found.rotation = wrot;
            }

            _geoRoot = found;
        }

        private void OnDestroy() => BindConfigEvents(false);

        // --- Event binding ---

        private void BindConfigEvents(bool bind)
        {
            if (_cfg == null) return;

            if (bind)
            {
                _cfg.OnScaleChanged += HandleScaleChanged;
                _cfg.OnRotationChanged += HandleRotationChanged;
                _cfg.OnFadeChanged += HandleFadeChanged;
                _cfg.OnEnabledChanged += HandleEnabledChanged;

                _cfg.OnNoiseSphereChanged += HandleNoiseSphereChanged;
                _cfg.OnSonarBoostChanged += HandleSonarBoostChanged;
                _cfg.OnSonarZoomMultChanged += HandleSonarZoomMultChanged;
            }
            else
            {
                _cfg.OnScaleChanged -= HandleScaleChanged;
                _cfg.OnRotationChanged -= HandleRotationChanged;
                _cfg.OnFadeChanged -= HandleFadeChanged;
                _cfg.OnEnabledChanged -= HandleEnabledChanged;

                _cfg.OnNoiseSphereChanged -= HandleNoiseSphereChanged;
                _cfg.OnSonarBoostChanged -= HandleSonarBoostChanged;
                _cfg.OnSonarZoomMultChanged -= HandleSonarZoomMultChanged;
            }
        }

        private void HandleScaleChanged(float s)
        {
            _mapScale = Mathf.Max(0.0001f, s);
        }

        private void HandleRotationChanged(float d)
        {
            // d = hodnota ze slideru (to co vidí hráč)
            // interně chceme: 0° → -121°
            _mapYawUserDeg = d + ROT_ZERO_BIAS_DEG;
        }

        private void HandleFadeChanged(float r) => ApplyFade(r);

        private void HandleEnabledChanged(bool enabled)
        {
            // Schovej/ukaž náš hologram + loď
            if (_holoRoot)
                _holoRoot.SetActive(enabled);

            if (_shipRotator)
                _shipRotator.gameObject.SetActive(enabled);

            // Přepínej vanilla prvky (Base + původní mini modely)
            if (_sonarRoot)
            {
                HoloUtils.SetActiveChild(_sonarRoot, "Base", !enabled);

                if (enabled)
                    ShipRig.DisableOriginalMiniModels(_sonarRoot);
                else
                    ShipRig.EnableOriginalMiniModels(_sonarRoot);
            }
        }

        private void HandleNoiseSphereChanged(bool show) => _noiseSphereEnabled = show;
        private void HandleSonarBoostChanged(bool use) => _useSonarTuning = use;
        private void HandleSonarZoomMultChanged(float m) => _sonarZoomMult = m;

        private void ApplyFade(float fade) => ApplyFadeScaled(fade);

        private void LateUpdate()
        {
            if (_holder == null || _cfg == null || !_cfg.Enabled)
                return;

            AdoptGeometryIntoScaleRoot();

            // sonar-specific zoom: základní scale * SonarZoomMult, ale jen když je sonar aktivní
            float zoomMult = (_sonarBoostActive && _useSonarTuning) ? _sonarZoomMult : 1f;
            _effectiveMapScale = _mapScale * zoomMult;

            // 0° na slideru = "dopředu" (už zkalibrováno přes ROT_ZERO_BIAS_DEG)
            float axesYaw = _mapYawUserDeg;                         // osy mapy (slider)
            float logicalYaw = _mapYawUserDeg + INTERNAL_YAW_OFFSET_DEG; // loď + interní fix

            // 0) ZOOM mapy
            if (_scaleRoot)
                _scaleRoot.localScale = Vector3.one * _effectiveMapScale;

            // 0b) ZOOM lodi – vždy podle efektivního zoomu mapy
            if (_shipClone != null)
            {
                float shipScale = _effectiveMapScale * SHIP_TO_MAP_SCALE_RATIO;
                _shipClone.transform.localScale = Vector3.one * shipScale;
            }

            // 1) osový uzel – souřadný systém pro MAPU
            if (_axesRoot)
                _axesRoot.localEulerAngles = new Vector3(0f, axesYaw, 0f);

            // 2) loď – slider + interní fix (stejný yaw jako mapa)
            if (_shipRotator)
                _shipRotator.localEulerAngles = new Vector3(0f, logicalYaw, 0f);

            // 3) POSUN – v souřadném systému PONORKY, spočítaný AŽ po zoomu
            if (_offsetNode && _shipRotator && _axesRoot)
            {
                // pivot pro offset = střed mapy
                Vector3 pivotWorld = _axesRoot.position;

                // škálování offsetu podle zoomu
                float scaleFactor = (_effectiveMapScale <= 0f) ? 1f : (_effectiveMapScale / OFFSET_REFERENCE_SCALE);
                Vector3 logicalOffset = _mapOffset * scaleFactor;

                // směry podle hologramu ponorky
                Vector3 f = _shipRotator.forward; // dopředu
                Vector3 r = _shipRotator.right;   // doprava
                Vector3 u = _shipRotator.up;      // nahoru

                Vector3 worldOffset =
                    r * logicalOffset.x +
                    u * logicalOffset.y +
                    f * logicalOffset.z;

                _offsetNode.position = pivotWorld + worldOffset;
            }


            // 4) interní korekce mapy (geometrie seaglide hologramu)
            if (_rotateRoot)
                _rotateRoot.localEulerAngles = new Vector3(0f, INTERNAL_YAW_OFFSET_DEG, 0f);

            // 5) fade přepočtený se zoomem (používá _effectiveMapScale)
            ApplyFadeScaled(_cfg.FadeRadius);

            // 6) Noise sphere – pouze posun + toggle
            if (_noiseSphere != null)
            {
                _noiseSphere.gameObject.SetActive(_noiseSphereEnabled);
                if (_noiseSphereEnabled)
                {
                    _noiseSphere.localPosition = _noiseBaseLocalPos + NOISE_LOCAL_OFFSET;
                }
            }
        }

        private void ApplyFadeScaled(float userFade)
        {
            if (_terrainLike == null)
                return;

            float fadeMult = 1f;

            // sonar aktivní + uživatel chce speciální chování
            if (_sonarBoostActive && _useSonarTuning && _cfg != null)
            {
                // SonarZoomMult je ve slideru, mapping Zoom->Fade je v Options
                fadeMult = _cfg.SonarFadeFactorFromZoom;
            }

            float effectiveUserFade = userFade * fadeMult;
            float applied = effectiveUserFade * Mathf.Max(_effectiveMapScale, 1e-4f);

            HoloUtils.TrySetField(_terrainLike, "fadeRadius", applied);

            if (_mapMaterial == null)
            {
                var mr = _holder ? _holder.GetComponentInChildren<MeshRenderer>(true) : null;
                if (mr != null) _mapMaterial = mr.sharedMaterial;
            }
            if (_mapMaterial != null)
            {
                foreach (var k in _fadeKeys)
                {
                    if (_mapMaterial.HasProperty(k))
                    {
                        _mapMaterial.SetFloat(k, applied);
                        break;
                    }
                }
            }
        }

    }
}
