using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HommClone.Creatures;
using HommClone.World;
using HommClone.UI;

namespace HommClone.Towns.UI
{
    public class TownRecruitmentUI : MonoBehaviour
    {
        public static TownRecruitmentUI Instance { get; private set; }
        public bool IsOpen => _modalObj != null && _modalObj.activeSelf;

        private GameObject _modalObj;
        private Transform _dwellingListContainer;
        private TownData _currentTown;
        private HeroData _visitingHero;
        private List<GameObject> _spawnedRowObjects = new List<GameObject>();

        public static TownRecruitmentUI GetOrCreateInstance(Transform parentCanvas = null)
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<TownRecruitmentUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("TownRecruitmentUI", typeof(RectTransform));
                    if (parentCanvas != null) obj.transform.SetParent(parentCanvas, false);
                    RectTransform rt = obj.GetComponent<RectTransform>();
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    Instance = obj.AddComponent<TownRecruitmentUI>();
                }
            }
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildUI();
            Hide();
        }

        private void BuildUI()
        {
            if (_modalObj != null) return;

            RectTransform selfRect = GetComponent<RectTransform>();
            if (selfRect == null) selfRect = gameObject.AddComponent<RectTransform>();
            selfRect.anchorMin = Vector2.zero;
            selfRect.anchorMax = Vector2.one;
            selfRect.offsetMin = Vector2.zero;
            selfRect.offsetMax = Vector2.zero;

            // Modal Dimmer
            _modalObj = new GameObject("RecruitmentModal", typeof(RectTransform), typeof(Image));
            _modalObj.transform.SetParent(transform, false);
            RectTransform mRect = _modalObj.GetComponent<RectTransform>();
            mRect.anchorMin = Vector2.zero;
            mRect.anchorMax = Vector2.one;
            mRect.offsetMin = Vector2.zero;
            mRect.offsetMax = Vector2.zero;
            _modalObj.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

            // Left Parchment Panel (Expanded Width & Height)
            GameObject panelObj = new GameObject("RecruitmentPanel", typeof(RectTransform), typeof(Image));
            panelObj.transform.SetParent(_modalObj.transform, false);
            RectTransform pRect = panelObj.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0f, 0f);
            pRect.anchorMax = new Vector2(0f, 1f);
            pRect.pivot = new Vector2(0f, 0.5f);
            pRect.offsetMin = new Vector2(35f, 25f);
            pRect.offsetMax = new Vector2(880f, -25f);

            Image pImg = panelObj.GetComponent<Image>();
            pImg.color = new Color(0.11f, 0.09f, 0.08f, 0.98f); // Dark parchment leather

            Outline pBorder = panelObj.AddComponent<Outline>();
            pBorder.effectColor = new Color(0.85f, 0.72f, 0.35f, 0.95f);
            pBorder.effectDistance = new Vector2(3f, -3f);

            // Title Bar
            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(panelObj.transform, false);
            RectTransform tRect = titleObj.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 1f);
            tRect.anchorMax = new Vector2(1f, 1f);
            tRect.sizeDelta = new Vector2(0f, 60f);
            tRect.anchoredPosition = new Vector2(0f, -30f);

            TextMeshProUGUI titleTxt = titleObj.GetComponent<TextMeshProUGUI>();
            titleTxt.text = "<color=#FFD700><b>🏰 Creature Recruitment Barracks</b></color>\n<size=12><color=#CCCCCC>Right-click any creature row to inspect detailed stats and abilities</color></size>";
            titleTxt.fontSize = 20;
            titleTxt.alignment = TextAlignmentOptions.Center;
            titleTxt.raycastTarget = false;

            // Close Button
            GameObject closeBtnObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnObj.transform.SetParent(panelObj.transform, false);
            RectTransform cRect = closeBtnObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(1f, 1f);
            cRect.anchorMax = new Vector2(1f, 1f);
            cRect.pivot = new Vector2(1f, 1f);
            cRect.sizeDelta = new Vector2(38f, 38f);
            cRect.anchoredPosition = new Vector2(-15f, -15f);

            closeBtnObj.GetComponent<Image>().color = new Color(0.85f, 0.25f, 0.25f);
            GameObject cTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            cTextObj.transform.SetParent(closeBtnObj.transform, false);
            RectTransform ctRect = cTextObj.GetComponent<RectTransform>();
            ctRect.anchorMin = Vector2.zero;
            ctRect.anchorMax = Vector2.one;
            ctRect.offsetMin = Vector2.zero;
            ctRect.offsetMax = Vector2.zero;
            var cTxt = cTextObj.GetComponent<TextMeshProUGUI>();
            cTxt.text = "✕";
            cTxt.alignment = TextAlignmentOptions.Center;
            cTxt.fontSize = 20;
            cTxt.raycastTarget = false;

            closeBtnObj.GetComponent<Button>().onClick.AddListener(Hide);

            // Scroll View for Dwellings List
            GameObject scrollObj = new GameObject("ScrollView", typeof(RectTransform), typeof(ScrollRect));
            scrollObj.transform.SetParent(panelObj.transform, false);
            RectTransform sRect = scrollObj.GetComponent<RectTransform>();
            sRect.anchorMin = Vector2.zero;
            sRect.anchorMax = Vector2.one;
            sRect.offsetMin = new Vector2(20f, 20f);
            sRect.offsetMax = new Vector2(-20f, -80f);

            ScrollRect scrollRect = scrollObj.GetComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;

            GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportObj.transform.SetParent(scrollObj.transform, false);
            RectTransform vRect = viewportObj.GetComponent<RectTransform>();
            vRect.anchorMin = Vector2.zero;
            vRect.anchorMax = Vector2.one;
            vRect.offsetMin = Vector2.zero;
            vRect.offsetMax = Vector2.zero;
            vRect.sizeDelta = Vector2.zero;
            scrollRect.viewport = vRect;

            GameObject contentObj = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentObj.transform.SetParent(viewportObj.transform, false);
            _dwellingListContainer = contentObj.transform;

            RectTransform ctContentRect = contentObj.GetComponent<RectTransform>();
            ctContentRect.anchorMin = new Vector2(0f, 1f);
            ctContentRect.anchorMax = new Vector2(1f, 1f);
            ctContentRect.pivot = new Vector2(0f, 1f);
            ctContentRect.anchoredPosition = Vector2.zero;
            ctContentRect.offsetMin = Vector2.zero;
            ctContentRect.offsetMax = Vector2.zero;
            ctContentRect.sizeDelta = Vector2.zero;

            var layout = contentObj.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childControlHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;

            var fitter = contentObj.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = ctContentRect;
        }

        public void Show(TownData town, HeroData visitingHero = null)
        {
            _currentTown = town;
            _visitingHero = visitingHero;
            _modalObj.SetActive(true);
            RefreshList();
        }

        public void Hide()
        {
            if (_modalObj != null) _modalObj.SetActive(false);
        }

        public void RefreshList()
        {
            foreach (var row in _spawnedRowObjects)
            {
                if (row != null) Destroy(row);
            }
            _spawnedRowObjects.Clear();

            if (_currentTown == null) return;

            var allCreatures = new List<CreatureData>(Resources.FindObjectsOfTypeAll<CreatureData>());
            var buildingTree = TownBuildingDatabase.GetBuildingTreeForFaction(_currentTown.faction);
            var gdm = GameDataManager.GetOrCreateInstance();
            int recruitOwner = (_visitingHero != null && gdm != null) ? (_visitingHero == gdm.player2Hero ? 2 : 1) : (_currentTown != null ? _currentTown.ownerPlayerIndex : 1);
            var playerRes = gdm?.GetResourcesForPlayer(recruitOwner);

            int rowsCreated = 0;
            foreach (var building in buildingTree)
            {
                if (building == null || building.category != TownBuildingCategory.Dwelling) continue;
                if (!_currentTown.HasBuilding(building.buildingId)) continue; // Must be constructed!

                int availableCount = _currentTown.GetDwellingReserve(building.associatedCreatureTier, building.isUpgradedDwelling);
                CreatureData creatureData = FindCreatureForTier(allCreatures, building.associatedCreatureTier, building.isUpgradedDwelling);

                int costPerUnit = GetCreatureGoldCost(building.associatedCreatureTier, building.isUpgradedDwelling);

                GameObject rowObj = new GameObject($"DwellingRow_{building.buildingId}", typeof(RectTransform), typeof(Image));
                rowObj.transform.SetParent(_dwellingListContainer, false);
                _spawnedRowObjects.Add(rowObj);

                RectTransform rRect = rowObj.GetComponent<RectTransform>();
                rRect.sizeDelta = new Vector2(0f, 80f);

                Image rImg = rowObj.GetComponent<Image>();
                rImg.color = new Color(0.18f, 0.15f, 0.13f, 0.95f);

                Outline rBorder = rowObj.AddComponent<Outline>();
                rBorder.effectColor = new Color(0.55f, 0.48f, 0.35f, 0.85f);
                rBorder.effectDistance = new Vector2(1.5f, -1.5f);

                // Creature Info Label
                GameObject infoObj = new GameObject("InfoText", typeof(RectTransform), typeof(TextMeshProUGUI));
                infoObj.transform.SetParent(rowObj.transform, false);
                RectTransform iRect = infoObj.GetComponent<RectTransform>();
                iRect.anchorMin = new Vector2(0f, 0f);
                iRect.anchorMax = new Vector2(0.58f, 1f);
                iRect.offsetMin = new Vector2(18f, 0f);
                iRect.offsetMax = new Vector2(0f, 0f);

                TextMeshProUGUI infoTxt = infoObj.GetComponent<TextMeshProUGUI>();
                string cName = creatureData != null ? creatureData.CreatureName : $"Tier {building.associatedCreatureTier} Unit";
                string tierLabel = $"Tier {building.associatedCreatureTier}" + (building.isUpgradedDwelling ? " Upgraded" : "");
                infoTxt.text = $"<b>{building.iconSymbol} {cName}</b>  <size=12><color=#AAAAAA>[{tierLabel}]</color></size>\n" +
                              $"<size=13><color=#FFD700>Cost: <b>{costPerUnit:N0} Gold</b></color>   |   <color=#88FF88>Available: <b>{availableCount:N0}</b></color>   |   <color=#88CCFF>Weekly: <b>+{building.baseWeeklyGrowth}</b></color></size>";
                infoTxt.fontSize = 15;
                infoTxt.alignment = TextAlignmentOptions.MidlineLeft;
                infoTxt.raycastTarget = false;

                // Right Click Tooltip
                UnityEngine.EventSystems.EventTrigger trigger = rowObj.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                UnityEngine.EventSystems.EventTrigger.Entry pointerClick = new UnityEngine.EventSystems.EventTrigger.Entry();
                pointerClick.eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick;
                pointerClick.callback.AddListener((data) =>
                {
                    UnityEngine.EventSystems.PointerEventData pData = (UnityEngine.EventSystems.PointerEventData)data;
                    if (pData.button == UnityEngine.EventSystems.PointerEventData.InputButton.Right)
                    {
                        if (creatureData != null)
                        {
                            string abText = (creatureData.Abilities != null && creatureData.Abilities.Count > 0) 
                                ? string.Join(", ", creatureData.Abilities.ConvertAll(a => a != null ? a.AbilityName : "")) 
                                : "None";

                            string info = $"<b><color=#FFD700>{creatureData.CreatureName}</color></b>\n" +
                                          $"<size=11>Atk: <b>{creatureData.Attack}</b> | Def: <b>{creatureData.Defense}</b> | HP: <b>{creatureData.MaxHealth}</b>\n" +
                                          $"Dmg: <b>{creatureData.MinDamage}-{creatureData.MaxDamage}</b> | Spd: <b>{creatureData.Speed}</b> | Init: <b>{creatureData.Initiative}</b>\n\n" +
                                          $"<b>Abilities:</b> <color=#88CCFF>{abText}</color></size>";
                            var screenUI = TownScreenUI.Instance ?? Object.FindFirstObjectByType<TownScreenUI>();
                            if (screenUI != null)
                            {
                                Vector2 mousePos = UnityEngine.InputSystem.Mouse.current != null
                                    ? UnityEngine.InputSystem.Mouse.current.position.ReadValue()
                                    : pData.position;
                                screenUI.ShowTooltip(mousePos, info);
                            }
                        }
                    }
                });
                trigger.triggers.Add(pointerClick);

                UnityEngine.EventSystems.EventTrigger.Entry pointerExit = new UnityEngine.EventSystems.EventTrigger.Entry();
                pointerExit.eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit;
                pointerExit.callback.AddListener((data) => { 
                    var screenUI = TownScreenUI.Instance ?? Object.FindFirstObjectByType<TownScreenUI>();
                    if (screenUI != null) screenUI.HideTooltip();
                });
                trigger.triggers.Add(pointerExit);

                // Recruit 1 Button
                GameObject recruit1Btn = CreateRecruitButton(rowObj.transform, "Recruit 1", new Vector2(490f, 0f), () =>
                {
                    RecruitUnits(building, creatureData, 1, costPerUnit, playerRes);
                }, availableCount >= 1 && playerRes != null && playerRes.gold >= costPerUnit);

                // Recruit Max Button
                int maxAffordable = (costPerUnit > 0 && playerRes != null) ? Mathf.Min(availableCount, playerRes.gold / costPerUnit) : availableCount;
                string maxBtnLabel = (availableCount == 0) ? "Sold Out (0)" : (maxAffordable < availableCount ? $"Recruit ({maxAffordable}/{availableCount})" : $"Recruit All ({availableCount})");
                GameObject recruitMaxBtn = CreateRecruitButton(rowObj.transform, maxBtnLabel, new Vector2(655f, 0f), () =>
                {
                    RecruitUnits(building, creatureData, maxAffordable, costPerUnit, playerRes);
                }, maxAffordable > 0);

                rowsCreated++;
            }

            if (rowsCreated == 0)
            {
                GameObject emptyObj = new GameObject("EmptyLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
                emptyObj.transform.SetParent(_dwellingListContainer, false);
                _spawnedRowObjects.Add(emptyObj);

                TextMeshProUGUI eTxt = emptyObj.GetComponent<TextMeshProUGUI>();
                eTxt.text = "<color=#AAAAAA><i>No creature dwellings built yet. Construct dwellings in the Town Building Tree to recruit troops!</i></color>";
                eTxt.fontSize = 14;
                eTxt.alignment = TextAlignmentOptions.Center;
                eTxt.raycastTarget = false;
            }
        }

        private GameObject CreateRecruitButton(Transform parent, string label, Vector2 pos, System.Action onClick, bool interactable)
        {
            GameObject btnObj = new GameObject("RecruitBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);

            RectTransform bRect = btnObj.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(0f, 0.5f);
            bRect.anchorMax = new Vector2(0f, 0.5f);
            bRect.pivot = new Vector2(0f, 0.5f);
            bRect.sizeDelta = new Vector2(150f, 44f);
            bRect.anchoredPosition = pos;

            Image bImg = btnObj.GetComponent<Image>();
            bImg.color = interactable ? new Color(0.22f, 0.50f, 0.22f, 0.95f) : new Color(0.30f, 0.30f, 0.30f, 0.6f);

            Outline bOutline = btnObj.AddComponent<Outline>();
            bOutline.effectColor = interactable ? new Color(0.4f, 0.8f, 0.4f, 0.8f) : new Color(0.2f, 0.2f, 0.2f, 0.4f);
            bOutline.effectDistance = new Vector2(1f, -1f);

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(btnObj.transform, false);
            RectTransform tRect = txtObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = Vector2.zero;
            tRect.offsetMax = Vector2.zero;

            TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.text = $"<b>{label}</b>";
            txt.fontSize = 13;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = interactable ? Color.white : new Color(0.7f, 0.7f, 0.7f);
            txt.raycastTarget = false;

            Button btn = btnObj.GetComponent<Button>();
            btn.interactable = interactable;
            btn.onClick.AddListener(() => onClick?.Invoke());

            return btnObj;
        }

        private void RecruitUnits(TownBuildingDefinition dwelling, CreatureData creature, int count, int costPerUnit, PlayerResources playerRes)
        {
            if (count <= 0 || dwelling == null || playerRes == null) return;
            int totalCost = count * costPerUnit;

            if (playerRes.gold < totalCost)
            {
                Debug.LogWarning("[TownRecruitmentUI] Not enough gold to recruit units!");
                return;
            }

            if (!_currentTown.DeductDwellingReserve(dwelling.associatedCreatureTier, dwelling.isUpgradedDwelling, count))
            {
                Debug.LogWarning("[TownRecruitmentUI] Not enough dwelling reserves!");
                return;
            }

            playerRes.gold -= totalCost;

            // Deliver troops to Visiting Hero if present, otherwise to Town Garrison!
            if (_visitingHero != null)
            {
                AddArmyUnits(_visitingHero.army, creature, count);
                Debug.Log($"[TownRecruitmentUI] Recruited {count}x {(creature != null ? creature.CreatureName : "units")} into Hero '{_visitingHero.heroName}'!");
            }
            else
            {
                AddArmyUnits(_currentTown.garrisonArmy, creature, count);
                Debug.Log($"[TownRecruitmentUI] Recruited {count}x {(creature != null ? creature.CreatureName : "units")} into Garrison of '{_currentTown.townName}'!");
            }

            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.PlayNotificationSound();
            }

            RefreshList();
            var townScreen = TownScreenUI.Instance;
            if (townScreen != null) townScreen.RefreshScreen();

            var resUI = FindFirstObjectByType<HommClone.UI.ResourceBarUI>();
            if (resUI != null) resUI.UpdateUI();
        }

        private void AddArmyUnits(List<ArmySlot> army, CreatureData creature, int count)
        {
            if (army == null || count <= 0) return;

            // 1. Stack onto existing slot of same creature type
            foreach (var slot in army)
            {
                if (slot != null && slot.creatureData != null && creature != null && (slot.creatureData == creature || slot.creatureData.CreatureName == creature.CreatureName))
                {
                    slot.count += count;
                    return;
                }
            }

            // 2. Place into first empty slot
            for (int i = 0; i < army.Count; i++)
            {
                if (army[i] == null || army[i].creatureData == null || army[i].count <= 0)
                {
                    army[i] = new ArmySlot(creature, count);
                    return;
                }
            }

            // 3. Append if army count < 7
            if (army.Count < 7)
            {
                army.Add(new ArmySlot(creature, count));
            }
        }

        private CreatureData FindCreatureForTier(List<CreatureData> pool, int tier, bool isUpgraded)
        {
            Faction targetFaction = _currentTown != null ? _currentTown.faction : Faction.Haven;

            if (pool != null && pool.Count > 0)
            {
                // 1. Exact match by Faction and Tier
                var match = pool.Find(c => c != null && c.FactionType == targetFaction && c.Tier == tier);
                if (match != null) return match;

                // 2. Name-based match for Tier 1 Necropolis (Skeleton) if FactionType was default
                if (targetFaction == Faction.Necropolis && tier == 1)
                {
                    var skel = pool.Find(c => c != null && (c.CreatureName.ToLower().Contains("skeleton") || c.name.ToLower().Contains("skeleton")));
                    if (skel != null) return skel;
                }

                // 3. Fallback to any creature with same Tier
                var tierMatch = pool.Find(c => c != null && c.Tier == tier);
                if (tierMatch != null) return tierMatch;
            }

            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm != null)
            {
                var targetHero = (targetFaction == Faction.Necropolis) ? gdm.player2Hero : gdm.player1Hero;
                if (targetHero != null && targetHero.army != null)
                {
                    var slot = targetHero.army.Find(s => s != null && s.creatureData != null && s.creatureData.Tier == tier);
                    if (slot != null) return slot.creatureData;
                }
            }

            return null;
        }

        private int GetCreatureGoldCost(int tier, bool isUpgraded)
        {
            int baseCost = tier switch
            {
                1 => 22,
                2 => 45,
                3 => 85,
                4 => 160,
                5 => 350,
                6 => 850,
                7 => 2500,
                _ => 50
            };
            return isUpgraded ? Mathf.CeilToInt(baseCost * 1.4f) : baseCost;
        }
    }
}
