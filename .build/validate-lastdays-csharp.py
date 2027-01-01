from pathlib import Path
import sys

from tree_sitter import Language, Parser
import tree_sitter_c_sharp

ROOT = Path(__file__).resolve().parents[1]
SOURCE_ROOT = ROOT / "Assets" / "Scripts"
EDITOR_ROOT = ROOT / "Assets" / "Editor"

language = Language(tree_sitter_c_sharp.language())
parser = Parser(language)

files = sorted(set(SOURCE_ROOT.rglob("*.cs")) | set(EDITOR_ROOT.rglob("*.cs")) )
if not files:
    print(f"No C# source files found under {SOURCE_ROOT}")
    sys.exit(1)

failed = False

def walk_nodes(node):
    yield node
    for child in node.children:
        yield from walk_nodes(child)

for path in files:
    source = path.read_bytes()
    tree = parser.parse(source)
    if tree.root_node.has_error:
        failed = True
        print(f"\nSYNTAX ERROR: {path.relative_to(ROOT)}")

        stack = [tree.root_node]
        while stack:
            node = stack.pop()
            if node.type == "ERROR" or node.is_missing:
                start = node.start_point
                end = node.end_point
                excerpt = source[node.start_byte:node.end_byte].decode("utf-8", errors="replace")
                print(
                    f"  {node.type} at {start.row + 1}:{start.column + 1}"
                    f" - {end.row + 1}:{end.column + 1}: {excerpt[:160]!r}"
                )
            stack.extend(reversed(node.children))

if failed:
    print("\nC# syntax validation failed.")
    sys.exit(1)


print(f"C# syntax validation passed: {len(files)} source files parsed without errors.")

# Guard the chapter hand-off and searchable-object progression against regressions.
bootstrap_path = SOURCE_ROOT / "GameBootstrap.cs"
bootstrap = bootstrap_path.read_text(encoding="utf-8")

mobile_hud_path = SOURCE_ROOT / "MobileHUD.cs"
mobile_hud = mobile_hud_path.read_text(encoding="utf-8")
editor_start = mobile_hud.index("private void DrawCharacterEditor()")
editor_end = mobile_hud.index("private int DrawChoiceRow", editor_start)
character_editor = mobile_hud[editor_start:editor_end]
mobile_error_display_checks = {
    "startup error text wraps on narrow screens":
        "errorStyle.wordWrap = true;" in character_editor,
    "startup error has room for two wrapped lines on phone screens":
        "height - 140f * scale" in character_editor and "36f * scale" in character_editor
        and "errorStyle.wordWrap = true;" in character_editor,
    "startup error font scales down with bounded mobile sizes":
        "Mathf.RoundToInt(13f * scale)" in character_editor
        and "Mathf.Clamp(Mathf.RoundToInt(13f * scale), 9, 15)" in character_editor,
}
failed_mobile_error_display = [
    name for name, passed in mobile_error_display_checks.items() if not passed
]
if failed_mobile_error_display:
    print("\\nMOBILE ERROR DISPLAY VALIDATION FAILED:")
    for name in failed_mobile_error_display:
        print(f"  - {name}")
    sys.exit(1)
print(f"Mobile startup-error display validation passed: {len(mobile_error_display_checks)} checks.")

character_draw_start = mobile_hud.index("private void DrawCharacterEditor()")
character_draw_end = mobile_hud.index("private void RandomizeAppearance()", character_draw_start)
character_draw = mobile_hud[character_draw_start:character_draw_end]
choice_start = mobile_hud.index("private int DrawChoiceRow")
choice_end = mobile_hud.index("private static Texture2D GetPortraitMaskTexture", choice_start)
choice_draw = mobile_hud[choice_start:choice_end]
preview_start = mobile_hud.index("private void DrawCharacterPreview")
preview_end = mobile_hud.index("private void LoadCharacterProfile", preview_start)
portrait_preview = mobile_hud[preview_start:preview_end]
save_start = mobile_hud.index("private void SaveCharacterProfile()")
save_end = mobile_hud.index("private void ResumeSavedGame()", save_start)
profile_save = mobile_hud[save_start:save_end]
portrait_texture_checks = {
    "character preview uses a reusable antialiased portrait mask":
        "if (portraitMaskTexture != null) return portraitMaskTexture;" in mobile_hud
        and "Mathf.SmoothStep(0.91f, 1f, distance)" in mobile_hud,
    "3D preview displays the isolated rendered survivor model":
        "EnsureCharacterPreview();" in portrait_preview
        and "characterPreviewCamera.Render();" in portrait_preview
        and "characterPreviewTexture" in portrait_preview,
    "3D preview camera and model are created from validated appearance selections":
        "private void EnsureCharacterPreview()" in mobile_hud
        and "Mathf.Clamp(skinToneIndex, 0, skin.Length - 1)" in mobile_hud
        and "Mathf.Clamp(hairColorIndex, 0, hair.Length - 1)" in mobile_hud,
    "portrait height adapts to short landscape phone screens":
        "float previewHeight = height * 0.53f;" in character_draw,
    "random appearance button is visible in the editor":
        '"СЛУЧАЙНЫЙ ОБРАЗ"' in character_draw and "RandomizeAppearance();" in character_draw,
    "random appearance updates all five appearance choices":
        all(f"{field}Index = Random.Range(0, {array}.Length);" in mobile_hud
            for field, array in (
                ("skinTone", "SkinToneNames"), ("hairStyle", "HairStyleNames"),
                ("hairColor", "HairColorNames"), ("jacketColor", "JacketColorNames"),
                ("pantsColor", "PantsColorNames"),
            )),
    "choice rows reject empty arrays and clamp stored indices":
        "if (options == null || options.Length == 0) return 0;" in choice_draw
        and "selected = Mathf.Clamp(selected, 0, options.Length - 1);" in choice_draw,
    "survivor name is normalized on load and save":
        "NormalizeSurvivorName(" in mobile_hud
        and "char.IsControl(safeCharacters[i])" in mobile_hud
        and 'safeCharacters[i] = \' \';' in mobile_hud
        and 'safeName.Replace("  ", " ")' in mobile_hud
        and "safeName.Substring(0, 22)" in mobile_hud,
    "saved appearance indices are bounded to their option lists":
        all(f"{field}Index = Mathf.Clamp({field}Index, 0, {array}.Length - 1);" in profile_save
            for field, array in (
                ("skinTone", "SkinToneNames"), ("hairStyle", "HairStyleNames"),
                ("hairColor", "HairColorNames"), ("jacketColor", "JacketColorNames"),
                ("pantsColor", "PantsColorNames"),
            )),
    "portrait texture is released when the HUD is destroyed":
        "private void OnDestroy()" in mobile_hud
        and "Destroy(portraitMaskTexture);" in mobile_hud,
}
failed_portrait_texture_checks = [
    name for name, passed in portrait_texture_checks.items() if not passed
]
if failed_portrait_texture_checks:
    print("\\nCHARACTER EDITOR VALIDATION FAILED:")
    for name in failed_portrait_texture_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Character editor validation passed: {len(portrait_texture_checks)} checks.")



# Startup errors must identify the world subsystem that failed. The Unity
# source parser cannot run the scene, so this guards the diagnostic path itself.
awake_start = bootstrap.index("private void Awake()")
awake_end = bootstrap.index("private void OnApplicationPause(bool paused)", awake_start)
awake_source = bootstrap[awake_start:awake_end]
startup_diagnostic_checks = {
    "startup errors include the active subsystem and exception details":
        'WorldStartupError = worldStartupStage + " — "' in awake_source
        and "exception.GetType().Name + \": \" + exception.Message" in awake_source,
    "startup diagnostics name the core generation stages":
        all(f'worldStartupStage = "{stage}";' in awake_source for stage in (
            "создание интерфейса",
            "освещение и камера",
            "город и жилые интерьеры",
            "игрок",
            "зомби",
            "больница",
            "промышленная зона",
            "финальная точка",
        )),
    "HUD construction is covered by the startup exception boundary":
        "try" in awake_source and "hud = gameObject.AddComponent<MobileHUD>();" in awake_source
        and "hud.Build();" in awake_source,
    "startup logs the complete exception stack trace":
        "Debug.LogException(exception);" in awake_source,
}
failed_startup_diagnostics = [
    name for name, passed in startup_diagnostic_checks.items() if not passed
]
if failed_startup_diagnostics:
    print("\\nSTARTUP DIAGNOSTIC VALIDATION FAILED:")
    for name in failed_startup_diagnostics:
        print(f"  - {name}")
    sys.exit(1)
print(f"Startup diagnostic validation passed: {len(startup_diagnostic_checks)} checks.")

appearance_start = bootstrap.index("private System.Collections.IEnumerator RebuildPlayerAppearance()")
appearance_end = bootstrap.index("public void StartNewGame(bool freeRoam)", appearance_start)
appearance_rebuild = bootstrap[appearance_start:appearance_end]
startup_hand_off_start = mobile_hud.index("private System.Collections.IEnumerator CompleteStartGame")
startup_hand_off_end = mobile_hud.index("private void ShowStartFailure", startup_hand_off_start)
startup_hand_off = mobile_hud[startup_hand_off_start:startup_hand_off_end]
startup_error_method_start = mobile_hud.index("private void ShowStartFailure")
startup_error_method_end = mobile_hud.index("private void Eat()", startup_error_method_start)
startup_error_method = mobile_hud[startup_error_method_start:startup_error_method_end]
appearance_recovery_checks = {
    "appearance rebuild validates the player root before replacing visuals":
        "Transform root = Player != null ? Player.transform : null;" in appearance_rebuild
        and "if (root == null)" in appearance_rebuild,
    "appearance rebuild records its original exception":
        "exception.GetType().Name" in appearance_rebuild and "exception.Message" in appearance_rebuild
        and "appearanceRebuildFailure =" in appearance_rebuild,
    "appearance rebuild always clears its pending state":
        "finally" in appearance_rebuild and "appearanceRebuildPending = false;" in appearance_rebuild,
    "new-game startup checks for an appearance rebuild failure":
        "bootstrap.AppearanceRebuildFailure" in startup_hand_off
        and "Не удалось применить внешность:" in startup_hand_off,
    "startup errors identify which startup stage failed":
        "ShowStartFailure(System.Exception exception, string stage)" in startup_error_method
        and '"ОШИБКА ЗАПУСКА • " + stage' in startup_error_method,
    "startup failure logs its full exception stack":
        "Debug.LogException(exception);" in startup_error_method,
}
failed_appearance_recovery_checks = [
    name for name, passed in appearance_recovery_checks.items() if not passed
]
if failed_appearance_recovery_checks:
    print("\\nAPPEARANCE / STARTUP RECOVERY VALIDATION FAILED:")
    for name in failed_appearance_recovery_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Appearance and startup recovery validation passed: {len(appearance_recovery_checks)} checks.")



# Vision rays must ignore the querying infected's own body colliders while
# continuing to respect the nearest world blocker.
zombie_path = SOURCE_ROOT / "ZombieAI.cs"
zombie = zombie_path.read_text(encoding="utf-8")
vision_start = zombie.index("private bool HasLineOfSight(Transform candidate)")
vision_end = zombie.index("private void CacheInfectedRig()", vision_start)
vision_method = zombie[vision_start:vision_end]
zombie_vision_checks = {
    "infected vision uses a reusable non-allocating ray buffer":
        "private RaycastHit[] visionHits = new RaycastHit[8];" in zombie
        and "Physics.RaycastNonAlloc(origin, ray / distance, visionHits" in vision_method,
    "infected vision ignores its own root and child colliders":
        "hitTransform == transform || hitTransform.IsChildOf(transform)" in vision_method,
    "infected vision selects the nearest non-self hit":
        "float nearestDistance = float.PositiveInfinity;" in vision_method
        and "if (hit.distance < nearestDistance)" in vision_method,
    "infected vision expands a saturated hit buffer without allocating every frame":
        "while (hitCount == visionHits.Length && visionHits.Length < 64)" in vision_method
        and "System.Array.Resize(ref visionHits" in vision_method,
    "infected vision fails closed if the maximum hit buffer remains saturated":
        "if (hitCount == visionHits.Length && visionHits.Length >= 64)" in vision_method
        and "return false;" in vision_method[
            vision_method.index("if (hitCount == visionHits.Length && visionHits.Length >= 64)"):
            vision_method.index("float nearestDistance = float.PositiveInfinity;")],
    "infected vision still respects walls and closed doors":
        "nearestTransform == null || nearestTransform == candidate" in vision_method
        and "nearestTransform.IsChildOf(candidate)" in vision_method,
}
failed_zombie_vision_checks = [
    name for name, passed in zombie_vision_checks.items() if not passed
]
if failed_zombie_vision_checks:
    print("\\nINFECTED VISION VALIDATION FAILED:")
    for name in failed_zombie_vision_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected vision validation passed: {len(zombie_vision_checks)} checks.")

# A mobile app can lose focus before Unity reports that it is paused. The game
# must checkpoint on either lifecycle callback to protect recent progress.
mobile_save_checks = {
    "game saves on Android pause": "private void OnApplicationPause(bool paused)" in bootstrap
        and "if (paused) SaveGame();" in bootstrap,
    "game saves when Android loses application focus": "private void OnApplicationFocus(bool hasFocus)" in bootstrap
        and "if (!hasFocus) SaveGame();" in bootstrap,
}
failed_mobile_save_checks = [
    name for name, passed in mobile_save_checks.items() if not passed
]
if failed_mobile_save_checks:
    print("\\nMOBILE CHECKPOINT VALIDATION FAILED:")
    for name in failed_mobile_save_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Mobile checkpoint validation passed: {len(mobile_save_checks)} checks.")

# Saved objective text is user-visible HUD content and may come from older or
# damaged PlayerPrefs. Bound it and strip control characters on both save/load.
objective_save_checks = {
    "saved objective text is normalized before writing PlayerPrefs":
        'PlayerPrefs.SetString("LastDays.SaveObjective", NormalizeSavedObjective(CurrentObjective, IsFreeRoam));' in bootstrap,
    "empty or missing saved objectives fall back to a mode-appropriate message":
        "if (string.IsNullOrWhiteSpace(value)) return fallback;" in bootstrap
        and 'NormalizeSavedObjective(\n                PlayerPrefs.GetString("LastDays.SaveObjective", ""), IsFreeRoam)' in bootstrap,
    "saved objective text strips control characters and has a strict length bound":
        "char.IsControl(safe[i])" in bootstrap and "normalized.Substring(0, 180)" in bootstrap,
}
failed_objective_save_checks = [
    name for name, passed in objective_save_checks.items() if not passed
]
if failed_objective_save_checks:
    print("\\nSAVED OBJECTIVE VALIDATION FAILED:")
    for name in failed_objective_save_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Saved objective validation passed: {len(objective_save_checks)} checks.")

mission_requirements = {
    "industrial district is created with the world": "BuildIndustrialDistrict();" in bootstrap,
    "industrial entrance starts the mission": "ReachIndustrialDepot()" in bootstrap and "IndustrialDepotEntranceTrigger" in bootstrap,
    "alarm emits noise while active": "game.EmitNoise(transform.position, 34f, 1.4f);" in bootstrap,
    "alarm can be silenced": "industrialAlarmDisabled = true;" in bootstrap,
    "alarm stops emitting noise after the panel is disabled":
        "public bool IndustrialAlarmActive => industrialMissionStarted && !industrialAlarmDisabled;" in bootstrap
        and "if (game == null || !game.IndustrialAlarmActive) return;" in bootstrap,
    "three fuel containers exist": bootstrap.count('CreateSearchableContainer("Канистра топлива') == 3,
    "dispatch log gates the return trip": '"industrial_dispatch_log"' in bootstrap and "industrialDispatchNoteFound = true;" in bootstrap,
    "chapter seven progress is saved and loaded": all(
        bootstrap.count(f'"LastDays.Save{key}"') >= 2
        for key in (
            "IndustrialMissionStarted",
            "IndustrialAlarmDisabled",
            "IndustrialFuelCanistersFound",
            "IndustrialDispatchNoteFound",
            "IndustrialMissionCompleted",
        )
    ),
    "chapter seven progress resets on new game": "industrialMissionStarted = false;" in bootstrap
        and "industrialFuelCanistersFound = 0;" in bootstrap
        and "industrialMissionCompleted = false;" in bootstrap,
    "chapter seven search is not blocked by the chapter six completion flag":
        "if (!schoolCampReached || undergroundMissionReturned) return false;" not in bootstrap,
    "mission tracker remains active after the bus chapter":
        "if (!schoolCampReached || busMissionCompleted) return false;" not in bootstrap
        and "if (!schoolCampReached || campaignCompleted) return false;" in bootstrap,
    "bus station is built with the world": "BuildBusStation();" in bootstrap and "private void BuildBusStation()" in bootstrap,
    "bus station trigger starts chapter eight": "ReachBusStation()" in bootstrap and "BusStationTrigger" in bootstrap,
    "battery and two engine parts are searchable": bootstrap.count('CreateSearchableContainer("Деталь двигателя') == 2
        and '"bus_battery"' in bootstrap and '"bus_engine_part"' in bootstrap,
    "route sheet is gated behind engine repair": '"bus_route_map"' in bootstrap and "busEnginePartsFound >= 2" in bootstrap,
    "bus chapter returns to camp and completes": "busMissionCompleted = true;" in bootstrap
        and "busRouteMapFound && !busMissionCompleted" in bootstrap,
    "bus chapter state is saved and loaded": all(
        bootstrap.count(f'"LastDays.Save{key}"') >= 2
        for key in ("BusMissionStarted", "BusBatteryFound", "BusEnginePartsFound", "BusRouteMapFound", "BusMissionCompleted")
    ),
    "bus chapter state resets on new game": "busMissionStarted = false;" in bootstrap
        and "busEnginePartsFound = 0;" in bootstrap and "busMissionCompleted = false;" in bootstrap,
    "persistent infected IDs include the bus station": "for (int i = 0; i < 46; i++)" in bootstrap
        and "CreateInfected(new Vector3(49f, 1f, 78f), 37);" in bootstrap,
    "relay station is built with the world": "BuildRelayStation();" in bootstrap and "private void BuildRelayStation()" in bootstrap,
    "relay entrance trigger starts chapter nine": "ReachRelayStation()" in bootstrap and "RelayStationTrigger" in bootstrap,
    "relay power switch unlocks signal buffer": '"relay_power_switch"' in bootstrap and "relayPowerRestored && !relaySignalRecovered" in bootstrap,
    "signal buffer unlocks frequency log": '"relay_signal_buffer"' in bootstrap and "relaySignalRecovered && !relayCoordinatesFound" in bootstrap,
    "frequency log unlocks camp return": '"relay_frequency_log"' in bootstrap and "relayCoordinatesFound = true;" in bootstrap,
    "relay light activates after power restoration": "RelayPowerLight" in bootstrap
        and "GameBootstrap.Instance.RelayPowerRestored" in bootstrap,
    "chapter nine completion unlocks the final checkpoint": "relayMissionCompleted = true;" in bootstrap
        and '"ГЛАВА 10 • Вернитесь к северному КПП' in bootstrap,
    "relay chapter state is saved and loaded": all(
        bootstrap.count(f'"LastDays.Save{key}"') >= 2
        for key in ("RelayMissionStarted", "RelayPowerRestored", "RelaySignalRecovered", "RelayCoordinatesFound", "RelayMissionCompleted")
    ),
    "relay chapter state resets on new game": "relayMissionStarted = false;" in bootstrap
        and "relayPowerRestored = false;" in bootstrap and "relayMissionCompleted = false;" in bootstrap,
    "persistent infected IDs include the relay station": "for (int i = 0; i < 46; i++)" in bootstrap
        and "CreateInfected(new Vector3(49f, 1f, -13f), 42);" in bootstrap,
    "final checkpoint is built with the world": "BuildFinalCheckpoint();" in bootstrap
        and "private void BuildFinalCheckpoint()" in bootstrap,
    "final checkpoint trigger starts chapter ten": "ReachFinalCheckpoint()" in bootstrap
        and "FinalCheckpointTrigger" in bootstrap,
    "final checkpoint contains generator, flare and gate objectives": all(
        key in bootstrap for key in (
            '"final_generator_fuse"',
            '"final_signal_flare"',
            '"final_gate_control"',
        )
    ),
    "chapter ten objectives are gated in sequence": all(
        phrase in bootstrap for phrase in (
            'if (missionKey == "final_generator_fuse") return !finalGeneratorRestored;',
            'if (missionKey == "final_signal_flare") return finalGeneratorRestored && !finalSignalFired;',
            'if (missionKey == "final_gate_control") return finalSignalFired && !finalGateOpened;',
        )
    ),
    "final gate completes the campaign": "campaignCompleted = true;" in bootstrap
        and '"КАМПАНИЯ ЗАВЕРШЕНА' in bootstrap,
    "final beacon and gate react to campaign state": "FinalGeneratorRestored => finalGeneratorRestored;" in bootstrap
        and "CampaignCompleted => campaignCompleted;" in bootstrap,
    "chapter ten state is saved and loaded": all(
        bootstrap.count(f'"LastDays.Save{key}"') >= 2
        for key in (
            "FinalCheckpointReached",
            "FinalGeneratorRestored",
            "FinalSignalFired",
            "FinalGateOpened",
            "CampaignCompleted",
        )
    ),
    "chapter ten state resets on new game": "finalCheckpointReached = false;" in bootstrap
        and "finalGeneratorRestored = false;" in bootstrap
        and "campaignCompleted = false;" in bootstrap,
    "persistent infected IDs include northern checkpoint": "for (int i = 0; i < 46; i++)" in bootstrap
        and "CreateInfected(new Vector3(0f, 1f, 101f), 45);" in bootstrap,
    "relay station infected avoid all searchable objective positions": all(
        spawn not in bootstrap
        for spawn in (
            "CreateInfected(new Vector3(44f, 1f, -15f),",
            "CreateInfected(new Vector3(54f, 1f, -11f),",
            "CreateInfected(new Vector3(52f, 1f, -6f),",
        )
    ),
}
failed_requirements = [name for name, passed in mission_requirements.items() if not passed]
if failed_requirements:
    print("\nMISSION PROGRESSION CHECK FAILED:")
    for name in failed_requirements:
        print(f"  - {name}")
    sys.exit(1)

print(f"Mission progression validation passed: {len(mission_requirements)} checks.")

# Residential doors must respond to both player and infected without closing
# while another tracked actor is still inside the trigger volume.
building_door_path = SOURCE_ROOT / "BuildingDoor.cs"
building_door = building_door_path.read_text(encoding="utf-8")
building_door_checks = {
    "door detects the survivor through parent colliders":
        "other.GetComponentInParent<PlayerController>()" in building_door,
    "door detects infected through parent colliders":
        "other.GetComponentInParent<ZombieAI>()" in building_door,
    "door tracks each actor collider without duplicate enter/stay counts":
        "Dictionary<int," in building_door and "HashSet<Collider>" in building_door
        and "colliders.Add(other);" in building_door
        and "private void OnTriggerStay(Collider other)" in building_door,
    "door removes only the collider that actually exited":
        "colliders.Remove(other);" in building_door
        and "if (colliders.Count == 0)" in building_door
        and "actorCollidersInside.Remove(actorId);" in building_door,
    "door prunes destroyed or disabled occupants":
        "private void RefreshOccupants()" in building_door
        and "entry.Value.RemoveWhere(collider =>" in building_door
        and "collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy" in building_door
        and "actorCollidersInside.Remove(actorsToRemove[i]);" in building_door,
    "door occupancy cleanup is throttled for mobile performance":
        "Time.unscaledTime >= nextOccupantRefreshAt" in building_door
        and "Time.unscaledTime + 0.15f" in building_door
        and "RefreshOccupants();" in building_door,
    "door stays open until every active actor collider exits":
        "wantsOpen = actorCollidersInside.Count > 0;" in building_door,
    "door animation delta is bounded after Android resume":
        "float frameDelta = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);" in building_door
        and "turnSpeed * frameDelta" in building_door,
    "door resets collider tracking when disabled":
        "actorCollidersInside.Clear();" in building_door and "wantsOpen = false;" in building_door,
    "door animation settings reject non-finite serialized values":
        "float.IsNaN(openAngle)" in building_door
        and "float.IsInfinity(openAngle)" in building_door
        and "float.IsNaN(turnSpeed)" in building_door
        and "float.IsInfinity(turnSpeed)" in building_door,
}
failed_building_door_checks = [
    name for name, passed in building_door_checks.items() if not passed
]
if failed_building_door_checks:
    print("\\nBUILDING DOOR AI VALIDATION FAILED:")
    for name in failed_building_door_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Building door AI validation passed: {len(building_door_checks)} checks.")

# A transient invalid transform or stat value must not destroy the last valid save.
save_write_checks = {
    "save writes reject non-finite player coordinates": all(
        part in bootstrap for part in (
            "!IsFiniteSaveValue(p.x)", "!IsFiniteSaveValue(p.y)", "!IsFiniteSaveValue(p.z)",
            "!IsFiniteSaveValue(yaw)",
        )
    ),
    "save writes reject player yaw outside Unity's euler range":
        "yaw < 0f || yaw > 360f" in bootstrap,
    "save writes reject player coordinates outside the generated world": all(
        part in bootstrap for part in ("Mathf.Abs(p.x) > 180f", "p.y < -2f || p.y > 20f", "Mathf.Abs(p.z) > 180f")
    ),
    "save writes reject invalid survival stats before touching PlayerPrefs": all(
        part in bootstrap for part in (
            "!IsFiniteSaveValue(PlayerStats.Health)", "!IsFiniteSaveValue(PlayerStats.Hunger)",
            "!IsFiniteSaveValue(PlayerStats.Thirst)", "!IsFiniteSaveValue(PlayerStats.Stamina)",
        )
    ),
    "invalid runtime save returns before changing the saved checkpoint": (
        'Skipped an invalid runtime save; the previous checkpoint was preserved.' in bootstrap
        and bootstrap.index("Skipped an invalid runtime save") < bootstrap.index('PlayerPrefs.SetFloat("LastDays.SaveX", p.x);')
    ),
    "validated yaw is the value persisted to the save": 'PlayerPrefs.SetFloat("LastDays.SaveYaw", yaw);' in bootstrap,
}
failed_save_write_checks = [name for name, passed in save_write_checks.items() if not passed]
if failed_save_write_checks:
    print("\\nSAVE WRITE SAFETY VALIDATION FAILED:")
    for name in failed_save_write_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Save write safety validation passed: {len(save_write_checks)} checks.")

# Guard the Android startup hand-off and melee collision rules against regressions.
hud_path = SOURCE_ROOT / "MobileHUD.cs"
player_path = SOURCE_ROOT / "PlayerController.cs"
hud = hud_path.read_text(encoding="utf-8")
player = player_path.read_text(encoding="utf-8")
startup_checks = {
    "new-game start is protected against repeated taps": "if (startInProgress) return;" in hud,
    "character appearance rebuild is awaited and its failure is checked before starting gameplay":
        "while (bootstrap != null && bootstrap.AppearanceRebuildPending && waitFrames < 120)" in hud
        and "bootstrap.AppearanceRebuildFailure" in hud
        and hud.index("bootstrap.AppearanceRebuildFailure") < hud.index("bootstrap.StartNewGame(freeRoam);"),
    "startup validates the world before entering gameplay":
        "if (GameBootstrap.Instance != bootstrap || !bootstrap.WorldReady)" in hud,
    "failed startup keeps the menu available":
        "characterEditorVisible = true;" in hud and "menuVisible = true;" in hud
        and "Time.timeScale = 0f;" in hud,
    "save restoration rejects unsupported or incomplete save versions":
        'PlayerPrefs.GetInt("LastDays.SaveVersion", 0) == 2' in bootstrap,
    "save restoration rejects non-finite player stats":
        "IsFiniteSaveValue(health)" in bootstrap and "IsFiniteSaveValue(hunger)" in bootstrap
        and "IsFiniteSaveValue(thirst)" in bootstrap and "IsFiniteSaveValue(stamina)" in bootstrap,
    "save restoration rejects invalid player coordinates":
        "Mathf.Abs(x) <= 180f" in bootstrap and "Mathf.Abs(z) <= 180f" in bootstrap
        and "y >= -2f && y <= 20f" in bootstrap,
    "save restoration rejects player yaw outside Unity's euler range":
        "IsFiniteSaveValue(yaw) && yaw >= 0f && yaw <= 360f" in bootstrap,
    "invalid save is discarded before restoring the player":
        "if (!HasValidSavedPlayerState())" in bootstrap
        and bootstrap.index("if (!HasValidSavedPlayerState())") < bootstrap.index('Player.transform.position = new Vector3(', bootstrap.index("public bool LoadSavedGame()")),
    "melee target selection checks line of sight": "if (!HasMeleeLineOfSight(zombie)) continue;" in player,
    "melee line of sight ignores triggers and rejects intervening colliders":
        "QueryTriggerInteraction.Ignore" in player
        and "return hitTransform == zombie.transform || hitTransform.IsChildOf(zombie.transform);" in player,
}
failed_startup_checks = [name for name, passed in startup_checks.items() if not passed]
if failed_startup_checks:
    print("\\nSTARTUP / COMBAT REGRESSION CHECK FAILED:")
    for name in failed_startup_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Startup and combat regression validation passed: {len(startup_checks)} checks.")

# Guard persistent world state so pickups, searched containers and killed infected
# remain absent after loading, while a fresh run restores the world.
world_pickup_path = SOURCE_ROOT / "WorldPickup.cs"
searchable_path = SOURCE_ROOT / "SearchableContainer.cs"
zombie_path = SOURCE_ROOT / "ZombieAI.cs"
world_pickup = world_pickup_path.read_text(encoding="utf-8")
searchable = searchable_path.read_text(encoding="utf-8")
zombie = zombie_path.read_text(encoding="utf-8")
world_persistence_checks = {
    "mission-locked containers throttle availability checks":
        "private float nextAvailabilityRefreshAt;" in searchable
        and "Time.unscaledTime < nextAvailabilityRefreshAt" in searchable
        and "Time.unscaledTime + 0.15f" in searchable
        and "RefreshMissionAvailability();" in searchable
        and "if (string.IsNullOrEmpty(missionKey) || Time.unscaledTime < nextAvailabilityRefreshAt)" in searchable,
    "pickup bob and rotation use a capped mobile frame delta":
        "float frameDelta = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);" in world_pickup
        and "spin += frameDelta;" in world_pickup
        and "55f * frameDelta" in world_pickup
        and "spin += Time.deltaTime;" not in world_pickup
        and "55f * Time.deltaTime" not in world_pickup,
    "collected supplies are persisted before they are destroyed":
        'PlayerPrefs.SetInt(pickup.persistenceKey, 1);' in world_pickup
        and world_pickup.index('PlayerPrefs.SetInt(pickup.persistenceKey, 1);')
        < world_pickup.index("Destroy(pickup.gameObject);"),
    "collected supplies are omitted when the world is rebuilt":
        '"LastDays.WorldPickup." + type' in bootstrap
        and "persistentWorldKeys.Add(persistenceKey);" in bootstrap
        and "if (PlayerPrefs.GetInt(persistenceKey, 0) != 0) return;" in bootstrap,
    "searched containers are persisted before they are destroyed":
        'PlayerPrefs.SetInt(container.persistenceKey, 1);' in searchable
        and searchable.index('PlayerPrefs.SetInt(container.persistenceKey, 1);')
        < searchable.index("Destroy(container.gameObject);"),
    "searched containers are omitted when the world is rebuilt":
        '"LastDays.WorldSearch."' in bootstrap
        and "if (PlayerPrefs.GetInt(persistenceKey, 0) != 0) return;" in bootstrap,
    "killed infected are recorded and skipped during world creation":
        'PlayerPrefs.SetInt("LastDays.KilledZombie." + infectedId, 1);' in bootstrap
        and 'PlayerPrefs.GetInt("LastDays.KilledZombie." + variant, 0) != 0) return;' in bootstrap,
    "new game clears pickup and container flags tracked during world creation":
        "foreach (string key in persistentWorldKeys) PlayerPrefs.DeleteKey(key);" in bootstrap
        and "persistentWorldKeys.Clear();" in bootstrap
        and "ClearPersistentWorldState();" in bootstrap,
    "new game clears every supported killed-infected flag":
        "for (int i = 0; i < 46; i++)" in bootstrap
        and 'PlayerPrefs.DeleteKey("LastDays.KilledZombie." + i);' in bootstrap,
    "inventory and world state are flushed together through the validated save path":
        "PlayerPrefs.Save();" in bootstrap
        and "SaveGame();" in bootstrap[bootstrap.index("public bool Collect(PickupType type)"):
            bootstrap.index("public void ReachRadioStation()")]
        and "SaveGame();" in bootstrap[bootstrap.index("public bool CompleteCampObjective"):
            bootstrap.index("public void OnZombieKilled")],
    "full inventory does not destroy a world pickup":
        "if (!game.CanCollect(pickup.Type)) return false;" in world_pickup
        and world_pickup.index("if (!game.CanCollect(pickup.Type)) return false;")
        < world_pickup.index("pickup.collected = true;")
        < world_pickup.index('PlayerPrefs.SetInt(pickup.persistenceKey, 1);')
        and "if (!game.Collect(pickup.Type))" in world_pickup
        and "pickup.collected = false;" in world_pickup,
    "full inventory does not consume a searchable supply container":
        "if (!isMissionObjective && !game.CanCollect(container.loot)) return false;" in searchable
        and searchable.index("if (!isMissionObjective && !game.CanCollect(container.loot)) return false;")
        < searchable.index("container.searched = true;")
        < searchable.index('PlayerPrefs.SetInt(container.persistenceKey, 1);')
        and "bool completed = isMissionObjective" in searchable
        and "container.searched = false;" in searchable,
    "all supply stacks reject overflow and invalid pickup types":
        "public bool Collect(PickupType type)" in bootstrap
        and all(part in bootstrap for part in (
            "PlayerStats.FoodItems >= 99",
            "PlayerStats.WaterBottles >= 99",
            "PlayerStats.Medkits >= 99",
            "PlayerStats.AmmoBoxes >= 99",
            "default:",
            'Debug.LogWarning("[LastDays] Ignored an invalid pickup type.");',
            "return true;",
        )),
}
failed_world_checks = [name for name, passed in world_persistence_checks.items() if not passed]
if failed_world_checks:
    print("\\nWORLD PERSISTENCE REGRESSION CHECK FAILED:")
    for name in failed_world_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"World persistence validation passed: {len(world_persistence_checks)} checks.")


# Infected steering should probe obstacles for both pursuit and wandering.
zombie_path = SOURCE_ROOT / "ZombieAI.cs"
zombie = zombie_path.read_text(encoding="utf-8")
infected_settings_checks = {
    "infected settings are sanitized during Awake":
        "SanitizeInfectedSettings();" in zombie[zombie.index("private void Awake"):zombie.index("private void SanitizeInfectedSettings")],
    "infected health has finite bounded defaults":
        "health = SafeFiniteClamp(health, 1f, 500f, 70f);" in zombie,
    "infected movement speed has finite bounded defaults":
        "moveSpeed = SafeFiniteClamp(moveSpeed, 0.1f, 5f, 1.35f);" in zombie,
    "infected detection range has finite bounded defaults":
        "detectionRange = SafeFiniteClamp(detectionRange, 1f, 60f, 19f);" in zombie,
    "infected settings reject NaN and infinity":
        "float.IsNaN(value) || float.IsInfinity(value)" in zombie
        and "return Mathf.Clamp(value, min, max);" in zombie,
}
failed_infected_settings = [name for name, passed in infected_settings_checks.items() if not passed]
if failed_infected_settings:
    print("\\nINFECTED SETTINGS VALIDATION FAILED:")
    for name in failed_infected_settings:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected settings validation passed: {len(infected_settings_checks)} checks.")

steering_method = zombie[zombie.index("private Vector3 GetSteeredDirection"):zombie.index("private Vector3 ApplyCrowdSeparation")]
zombie_update = zombie[zombie.index("private void Update()"):zombie.index("private bool HasLineOfSight")]
obstacle_steering_checks = {
    "infected pursuit uses cached obstacle-aware steering":
        "Vector3 direction = GetSteeredDirection(desiredDirection);" in zombie_update,
    "infected wandering uses cached obstacle-aware steering":
        "direction = GetSteeredDirection(direction);" in zombie,
    "steering physics refresh is throttled to a mobile-friendly interval":
        "Random.Range(0.10f, 0.16f)" in steering_method
        and "Time.time >= nextSteeringUpdateAt" in steering_method,
    "crowd separation and obstacle probes run only on a steering refresh":
        "ApplyCrowdSeparation(normalizedDesired)" in steering_method
        and "AvoidObstacles(" in steering_method
        and "ApplyCrowdSeparation(" not in zombie_update,
    "cached steering returns a normalized direction":
        "cachedSteeringDirection.Normalize();" in steering_method
        and "return cachedSteeringDirection;" in steering_method,
    "obstacle probes use non-allocating physics query semantics":
        "Physics.SphereCastNonAlloc(origin, radius, direction, obstacleHits" in zombie
        and "TryGetObstacleHit(" in zombie
        and "origin, candidate, probeRadius, probeDistance, out RaycastHit hit" in zombie
        and "QueryTriggerInteraction.Ignore" in zombie
        and "obstacleTransform.IsChildOf(transform)" in zombie,
    "obstacle steering ignores survivor and infected actor colliders":
        "obstacle.GetComponentInParent<ZombieAI>() != null" in zombie
        and "obstacle.GetComponentInParent<PlayerController>() != null" in zombie
        and "Treating the survivor as a wall" in zombie,
    "infected evaluate a shared fan of forward and lateral steering angles":
        "private static readonly float[] SteeringAngles = { 0f, -30f, 30f, -60f, 60f, -90f, 90f, 145f, -145f };" in zombie
        and "for (int i = 0; i < SteeringAngles.Length; i++)" in zombie,
    "infected score candidate directions by clearance and target alignment":
        "float clearance = blocked ? Mathf.Clamp(hit.distance, 0f, probeDistance) : probeDistance;" in zombie
        and "float alignment = Vector3.Dot(candidate, desiredDirection);" in zombie
        and "float score = clearance + alignment * 0.35f;" in zombie,
    "infected retain the best available direction even when every probe is blocked":
        "float bestScore = float.NegativeInfinity;" in zombie
        and "Vector3 bestDirection = desiredDirection;" in zombie
        and "return bestDirection;" in zombie,
    "infected steering candidates are normalized and ignore zero vectors":
        "if (candidate.sqrMagnitude < 0.0001f) continue;" in zombie
        and "candidate.Normalize();" in zombie,
    "infected detect stalled pursuit":
        "progress.sqrMagnitude < 0.025f && chasing && distance > 1.8f" in zombie,
    "infected vision checks are staggered after spawn":
        "nextVisionCheckAt = Time.time + Random.Range(0f, 0.26f);" in zombie,
    "infected progress checks are staggered after spawn":
        "nextProgressCheckAt = Time.time + Random.Range(0.35f, 0.8f);" in zombie,
    "infected steering refreshes are staggered after spawn":
        "nextSteeringUpdateAt = Time.time + Random.Range(0f, 0.16f);" in zombie
        and "cachedSteeringDirection = transform.forward;" in zombie,
    "stalled infected briefly use lateral recovery steering":
        "stuckUntil = Time.time + 0.65f;" in zombie
        and "Quaternion.Euler(0f, turn, 0f) * desiredDirection" in zombie,
}
failed_obstacle_checks = [name for name, passed in obstacle_steering_checks.items() if not passed]
if failed_obstacle_checks:
    print("\\nINFECTED STEERING REGRESSION CHECK FAILED:")
    for name in failed_obstacle_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected steering validation passed: {len(obstacle_steering_checks)} checks.")

# Damage must provoke an infected to investigate the survivor's last known position.
provocation_checks = {
    "infected pursuit includes the provoked state":
        "Time.time < provokedUntil" in zombie,
    "melee damage records the survivor position":
        "lastHeardNoisePosition = GameBootstrap.Instance.Player.transform.position;" in zombie,
    "melee damage starts a provocation window":
        "provokedUntil = Time.time + 8f;" in zombie,
    "damage provocation refreshes the last-known-position timestamp":
        "lastNoiseHeardAt = Time.time;" in zombie,
}
failed_provocation_checks = [name for name, passed in provocation_checks.items() if not passed]
if failed_provocation_checks:
    print("\\nINFECTED PROVOCATION VALIDATION FAILED:")
    for name in failed_provocation_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected provocation validation passed: {len(provocation_checks)} checks.")


# Sound stimuli must reject corrupt values and remain bounded for mobile AI.
noise_checks = {
    "sound stimuli reject non-finite position and radius values":
        "IsFiniteNoiseValue(position.x)" in bootstrap
        and "IsFiniteNoiseValue(position.y)" in bootstrap
        and "IsFiniteNoiseValue(position.z)" in bootstrap
        and "IsFiniteNoiseValue(radius)" in bootstrap,
    "sound stimuli reject non-finite durations":
        "IsFiniteNoiseValue(duration)" in bootstrap,
    "sound stimuli have bounded radius and lifetime":
        "Mathf.Min(radius, 200f)" in bootstrap
        and "Mathf.Min(duration, 30f)" in bootstrap,
    "sound stimuli are ignored after game over or for non-positive values":
        "if (IsGameOver ||" in bootstrap and "radius <= 0f || duration <= 0f) return;" in bootstrap,
}
failed_noise_checks = [name for name, passed in noise_checks.items() if not passed]
if failed_noise_checks:
    print("\\nSOUND STIMULUS VALIDATION FAILED:")
    for name in failed_noise_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Sound stimulus validation passed: {len(noise_checks)} checks.")

# Walking should create faint local footsteps while sneaking remains quiet.
movement_noise_path = SOURCE_ROOT / "PlayerController.cs"
movement_noise = movement_noise_path.read_text(encoding="utf-8")
footstep_checks = {
    "ordinary movement emits periodic quiet footsteps":
        "nextWalkNoiseAt = Time.time + 1.15f;" in movement_noise
        and "EmitNoise(transform.position, 5.5f, 0.45f)" in movement_noise,
    "sneaking suppresses ordinary footsteps":
        "else if (!IsSneaking && !wantsSprint && input.sqrMagnitude > 0.05f" in movement_noise,
    "sprinting retains its louder separate sound":
        "EmitNoise(transform.position, 15f, 2.8f)" in movement_noise,
}
failed_footstep_checks = [name for name, passed in footstep_checks.items() if not passed]
if failed_footstep_checks:
    print("\\nFOOTSTEP STEALTH VALIDATION FAILED:")
    for name in failed_footstep_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Footstep stealth validation passed: {len(footstep_checks)} checks.")



# Guard survivor inventory and statistics restoration against corrupt values.
stats_path = SOURCE_ROOT / "SurvivalStats.cs"
stats = stats_path.read_text(encoding="utf-8")
survivor_save_checks = {
    "survivor inventory is included in save data":
        all(f'PlayerPrefs.SetInt("LastDays.Save{key}"' in bootstrap
            for key in ("Food", "Water", "Medkits", "Ammo")),
    "survivor inventory is restored from save data":
        all(f'PlayerPrefs.GetInt("LastDays.Save{key}", 0)' in bootstrap
            for key in ("Food", "Water", "Medkits", "Ammo")),
    "restored inventory quantities are bounded":
        all(f'{field} = Mathf.Clamp({source}, 0, 99);' in stats
            for field, source in (("FoodItems", "food"), ("WaterBottles", "water"),
                                  ("Medkits", "medkits"), ("AmmoBoxes", "ammo"))),
    "restored survival meters reject non-finite values and remain bounded":
        "float.IsNaN(value) || float.IsInfinity(value)" in stats
        and "return Mathf.Clamp(value, 0f, 100f);" in stats
        and all(f'{name} = ClampFinite({name.lower()}, 100f);' in stats
            for name in ("Health", "Hunger", "Thirst", "Stamina")),
    "consuming food saves the updated inventory and hunger":
        "FoodItems--;" in stats and "GameBootstrap.Instance?.SaveGame();" in stats
        and "Hunger = Mathf.Min(100f, Hunger + 42f);" in stats,
    "consuming water saves the updated inventory and thirst":
        "WaterBottles--;" in stats and "Thirst = Mathf.Min(100f, Thirst + 48f);" in stats,
    "using a medkit saves the updated inventory and health":
        "Medkits--;" in stats and "Health = Mathf.Min(100f, Health + 48f);" in stats,
    "restored kill statistic is bounded":
        'kills = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.SaveKills", 0), 0, 999999);' in bootstrap,
    "new game resets all survivor inventory":
        all(f'{name} = 0;' in stats[stats.index("public void ResetForNewGame()"):stats.index("public void Restore(")]
            for name in ("FoodItems", "WaterBottles", "Medkits", "AmmoBoxes")),
}
failed_survivor_checks = [name for name, passed in survivor_save_checks.items() if not passed]
if failed_survivor_checks:
    print("\\nSURVIVOR SAVE REGRESSION CHECK FAILED:")
    for name in failed_survivor_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Survivor save validation passed: {len(survivor_save_checks)} checks.")

# The save version marker must be committed only after every payload field.
save_method_start = bootstrap.index("public void SaveGame()")
save_method_end = bootstrap.index("private static bool IsFiniteSaveValue", save_method_start)
save_method = bootstrap[save_method_start:save_method_end]
save_version_checks = {
    "save version marker is written after the last payload field":
        save_method.rfind('PlayerPrefs.SetInt("LastDays.SaveVersion", 2);')
        > save_method.rfind('PlayerPrefs.SetString("LastDays.SaveObjective", CurrentObjective ?? "");'),
    "save version marker is written before the final disk flush":
        save_method.rfind('PlayerPrefs.SetInt("LastDays.SaveVersion", 2);')
        < save_method.rfind("PlayerPrefs.Save();"),
    "mission rewards are accepted only while their objective is available":
        "if (!CanSearchCampObjective(missionKey)) return false;" in bootstrap[
            bootstrap.index("public bool CompleteCampObjective"):bootstrap.index("public void OnZombieKilled")
        ],
    "pharmacy reward remains available when the medkit stack is full":
        'if (missionKey == "pharmacy_supply" &&' in bootstrap
        and "PlayerStats.Medkits >= 99" in bootstrap
        and 'hud?.SetMessage("НЕТ МЕСТА • Освободи слот для аптечки, затем обыщи шкаф.");' in bootstrap
        and bootstrap.index("PlayerStats.Medkits >= 99") < bootstrap.index("pharmacySupplyFound = true;"),
    "one-time pharmacy reward is guarded by its persistent mission flag":
        "return campReturned && !pharmacyReturned && !pharmacySupplyFound;" in bootstrap
        and "pharmacySupplyFound = true;" in bootstrap,
    "final campaign completion cannot be triggered before the gate objective":
        "if (missionKey == \"final_gate_control\") return finalSignalFired && !finalGateOpened;" in bootstrap
        and "finalGateOpened = true;" in bootstrap
        and "campaignCompleted = true;" in bootstrap,
}
failed_save_version_checks = [name for name, passed in save_version_checks.items() if not passed]
if failed_save_version_checks:
    print("\\nSAVE / MISSION REWARD REGRESSION CHECK FAILED:")
    for name in failed_save_version_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Save ordering and mission reward validation passed: {len(save_version_checks)} checks.")








# Keep the visual pass grounded in runtime-built scene objects, not reference-only artwork.
world_visual_checks = {
    "main town generation invokes the atmosphere pass":
        "BuildTownAtmosphere();" in bootstrap and "private void BuildTownAtmosphere()" in bootstrap,
    "town streets receive overhead utility cables":
        "CreateUtilityCable(new Vector3(-8.1f, 5.28f, -7.8f)" in bootstrap
        and "private void CreateUtilityCable(" in bootstrap,
    "street decoration cannot block player movement":
        "if (itemCollider != null) itemCollider.enabled = false;" in bootstrap,
    "abandoned houses include boarded windows":
        "Boarded window upper plank" in bootstrap and "Boarded window diagonal plank" in bootstrap,
    "pharmacy and hospital have readable Russian signs":
        '"АПТЕКА"' in bootstrap and '"БОЛЬНИЦА"' in bootstrap,
    "industrial depot and bus station have readable signs":
        '"ТОПЛИВНЫЙ СКЛАД"' in bootstrap and '"АВТО\\nСТАНЦИЯ"' in bootstrap,
    "relay station and final checkpoint have landmark signs":
        '"РАДИОУЗЕЛ"' in bootstrap and '"СЕВЕРНЫЙ КПП • ЭВАКУАЦИЯ"' in bootstrap,
}
failed_world_visual_checks = [name for name, passed in world_visual_checks.items() if not passed]
if failed_world_visual_checks:
    print("\\nWORLD VISUAL REGRESSION CHECK FAILED:")
    for name in failed_world_visual_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"World visual validation passed: {len(world_visual_checks)} checks.")

# Keep the reference-inspired camera as the default while preserving the third-person option.
player_controller_path = SOURCE_ROOT / "PlayerController.cs"
player_controller = player_controller_path.read_text(encoding="utf-8")
isometric_camera_checks = {
    "isometric camera is enabled by default":
        "[SerializeField] private bool startInIsometricView = true;" in player_controller
        and "IsIsometric = startInIsometricView;" in player_controller,
    "angled camera uses an overhead three-quarter pitch":
        "private float isometricPitch = 52f;" in player_controller
        and "private float isometricYaw = 45f;" in player_controller,
    "camera remains orthographic in isometric mode":
        "playerCamera.orthographic = IsIsometric;" in player_controller
        and "playerCamera.orthographicSize = isometricZoom;" in player_controller,
    "third-person camera remains available as a toggle":
        "IsIsometric = !IsIsometric;" in player_controller
        and "playerCamera.fieldOfView = 65f;" in player_controller,
    "isometric movement follows the visible screen axes":
        "direction = screenRight * input.x + screenForward * input.y;" in player_controller,
    "roofs hide only near the survivor in isometric view":
        "player.IsIsometric" in bootstrap and "delta.sqrMagnitude <= hideRadius * hideRadius" in bootstrap,
}
failed_isometric_camera_checks = [name for name, passed in isometric_camera_checks.items() if not passed]
if failed_isometric_camera_checks:
    print("\nISOMETRIC CAMERA REGRESSION CHECK FAILED:")
    for name in failed_isometric_camera_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Isometric camera validation passed: {len(isometric_camera_checks)} checks.")

# Keep recently added isometric interior dressing present and non-blocking.
interior_detail_checks = {
    "hospital treatment bays have paired privacy curtains":
        "CreatePrivacyCurtain(\"Hospital bed bay \" + i + \" north curtain\"" in bootstrap
        and "CreatePrivacyCurtain(\"Hospital bed bay \" + i + \" south curtain\"" in bootstrap,
    "privacy curtain builder creates folded fabric and a rail":
        "private void CreatePrivacyCurtain(" in bootstrap
        and "fabric fold " in bootstrap and "ceiling rail" in bootstrap and "lower hem" in bootstrap,
    "hospital beds have IV stands and fluid bags":
        "Hospital IV stand pole " in bootstrap and "Hospital IV fluid bag " in bootstrap,
    "pharmacy shelves contain individual medicine cartons and bottles":
        "Pharmacy west shelf carton " in bootstrap
        and "Pharmacy east shelf carton " in bootstrap
        and "Pharmacy rear medicine bottle " in bootstrap,
    "pharmacy checkout contains supply boxes":
        "Pharmacy checkout supply box " in bootstrap,
    "starter house has layered rug and wall picture":
        "Starter house woven floor rug" in bootstrap
        and "Starter house rug border" in bootstrap
        and "Starter house framed wall picture" in bootstrap,
    "starter house has floor lamp and potted plant":
        "Starter house floor lamp stem" in bootstrap
        and "Starter house potted plant" in bootstrap,
    "new curtain and room decorations use non-blocking helper":
        "if (itemCollider != null) itemCollider.enabled = false;" in bootstrap
        and "CreateDecoration(PrimitiveType.Cube, label + \" fabric fold \" + i" in bootstrap,
}
failed_interior_detail_checks = [name for name, passed in interior_detail_checks.items() if not passed]
if failed_interior_detail_checks:
    print("\nINTERIOR DETAIL REGRESSION CHECK FAILED:")
    for name in failed_interior_detail_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Interior detail validation passed: {len(interior_detail_checks)} checks.")

# In isometric mode, nearby interior walls must yield the view into rooms and return afterward.
def method_segment(source, start_marker, end_marker):
    start = source.index(start_marker)
    end = source.index(end_marker, start + len(start_marker))
    return source[start:end]

wall_reveal_checks = {
    "starter house interior walls reveal the room":
        "CreateIsometricOccluder(" in method_segment(bootstrap, "private void BuildStarterHouseInterior", "private void BuildLootHouseInterior"),
    "loot house partitions reveal the rooms":
        "CreateIsometricOccluder(" in method_segment(bootstrap, "private void BuildLootHouseInterior", "private void BuildStreetDetails"),
    "pharmacy interior walls reveal the shop":
        "CreateIsometricOccluder(" in method_segment(bootstrap, "private void BuildPharmacy", "private void BuildHospital"),
    "hospital walls and corridor dividers reveal treatment rooms":
        "CreateIsometricOccluder(" in method_segment(bootstrap, "private void BuildHospital", "private void BuildUndergroundTunnel"),
    "school camp walls reveal the survivor shelter":
        "CreateIsometricOccluder(" in method_segment(bootstrap, "private void BuildSchoolCamp", "private GameObject CreatePrimitive"),
    "wall occluder uses the established proximity visibility component":
        "private GameObject CreateIsometricOccluder(" in bootstrap
        and "visibility.Initialize(hideRadius);" in bootstrap,
    "walls only hide in isometric view and restore when the player leaves":
        "player.IsIsometric" in bootstrap and "bool shouldBeVisible = !shouldHide;" in bootstrap and "roofRenderer.enabled = shouldBeVisible;" in bootstrap,
}
failed_wall_reveal_checks = [name for name, passed in wall_reveal_checks.items() if not passed]
if failed_wall_reveal_checks:
    print("\nISOMETRIC WALL REVEAL REGRESSION CHECK FAILED:")
    for name in failed_wall_reveal_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Isometric wall reveal validation passed: {len(wall_reveal_checks)} checks.")

# Character readability and mobile visibility polling are guarded against regressions.
survivor_visual = method_segment(bootstrap, "private void BuildSurvivorVisual", "public void ApplyCharacterAppearance")
infected_visual = method_segment(bootstrap, "private void BuildInfectedVisual", "private GameObject CreateCharacterPart")
visibility_component = bootstrap[bootstrap.index("public sealed class IsometricRoofVisibility"): ]
character_readability_checks = {
    "survivor has readable face details":
        "Survivor eye" in survivor_visual and "Survivor pupil" in survivor_visual and "Survivor mouth" in survivor_visual,
    "survivor outfit has chest pockets and centre seam":
        "Survivor jacket chest pocket left" in survivor_visual
        and "Survivor jacket chest pocket right" in survivor_visual
        and "Survivor jacket centre seam" in survivor_visual,
    "survivor backpack straps and utility belt are present":
        "Survivor backpack shoulder strap left" in survivor_visual
        and "Survivor backpack shoulder strap right" in survivor_visual
        and "Survivor utility belt" in survivor_visual,
    "infected have distinct facial and torn clothing details":
        "Infected dark eye" in infected_visual
        and "Infected facial wound" in infected_visual
        and "Infected torn shirt patch" in infected_visual,
    "visibility checks use a bounded refresh interval":
        "VisibilityRefreshInterval = 0.10f" in visibility_component
        and "Time.time < nextVisibilityCheckAt" in visibility_component,
    "visibility refresh is rescheduled instead of running every frame":
        "nextVisibilityCheckAt = Time.time + VisibilityRefreshInterval;" in visibility_component,
    "hidden walls and roofs restore renderer visibility outside the hide radius":
        "bool shouldBeVisible = !shouldHide;" in visibility_component
        and "if (roofRenderer.enabled != shouldBeVisible)" in visibility_component,
}
failed_character_readability_checks = [name for name, passed in character_readability_checks.items() if not passed]
if failed_character_readability_checks:
    print("\nCHARACTER / VISIBILITY REGRESSION CHECK FAILED:")
    for name in failed_character_readability_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Character and visibility validation passed: {len(character_readability_checks)} checks.")

# The survivor school camp needs a readable, accessible interior in the isometric camera.
school_camp = method_segment(bootstrap, "private void BuildSchoolCamp", "private void BuildCampCot")
camp_cot = method_segment(bootstrap, "private void BuildCampCot", "private void BuildSurvivorTent")
survivor_tent = method_segment(bootstrap, "private void BuildSurvivorTent", "private GameObject CreateIsometricOccluder")
school_camp_checks = {
    "school roof is an isometric occluder":
        'CreateIsometricOccluder(PrimitiveType.Cube, "School roof"' in school_camp,
    "six camp cots are generated in two rows of three":
        "for (int row = 0; row < 3; row++)" in school_camp
        and 'BuildCampCot(new Vector3(-5.25f' in school_camp
        and 'BuildCampCot(new Vector3(5.25f' in school_camp,
    "camp cots contain frame, mattress, blanket and pillow":
        all(part in camp_cot for part in ('" frame"', '" mattress"', '" blanket"', '" pillow"')),
    "camp cot supports remain decorative and non-blocking":
        'CreateDecoration(PrimitiveType.Cylinder, label + " leg"' in camp_cot,
    "school shelter includes lockers, a briefing table and ration crates":
        all(part in school_camp for part in ("School shelter supply locker west",
            "School shelter supply locker east", "School shelter briefing table", "School ration crate ")),
    "school shelter includes a readable evacuation notice":
        "School shelter evacuation notice board" in school_camp
        and '"ПУНКТ СБОРА\\nЭВАКУАЦИЯ"' in school_camp,
    "school shelter warm light is mobile-friendly":
        "School shelter warm ceiling lamp" in school_camp
        and "shelterLamp.shadows = LightShadows.None;" in school_camp,
    "exterior survivor tents use angled canvas and open entrances":
        all(part in survivor_tent for part in ("left sloping canvas", "right sloping canvas",
            "front left entrance flap", "front right entrance flap", "ground mat")),
    "both survivor tents use the detailed tent builder":
        school_camp.count("BuildSurvivorTent(new Vector3(") == 2,
}
failed_school_camp_checks = [name for name, passed in school_camp_checks.items() if not passed]
if failed_school_camp_checks:
    print("\nSCHOOL CAMP VISUAL REGRESSION CHECK FAILED:")
    for name in failed_school_camp_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"School camp visual validation passed: {len(school_camp_checks)} checks.")

# Guard the graphics settings panel against overlapping controls and corrupt PlayerPrefs.
mobile_hud_path = SOURCE_ROOT / "MobileHUD.cs"
mobile_hud = mobile_hud_path.read_text(encoding="utf-8")
settings_and_camp_checks = {
    "camera sensitivity is sanitized on load":
        "!float.IsNaN(savedLookSensitivity) && !float.IsInfinity(savedLookSensitivity)" in mobile_hud
        and "Mathf.Clamp(savedLookSensitivity, 0.04f, 0.30f)" in mobile_hud,
    "audio volume is sanitized on load":
        "!float.IsNaN(savedVolume) && !float.IsInfinity(savedVolume)" in mobile_hud
        and "Mathf.Clamp01(savedVolume)" in mobile_hud,
    "saved frame rate is restricted to supported presets":
        "graphicsFps != 30 && graphicsFps != 45 && graphicsFps != 60" in mobile_hud
        and "graphicsFps = 45;" in mobile_hud,
    "render scale index is bounded before indexing":
        "renderScaleIndex = Mathf.Clamp(PlayerPrefs.GetInt(\"LastDays.RenderScale\", 0), 0, 2);" in mobile_hud
        and "renderScaleIndex = Mathf.Clamp(renderScaleIndex, 0, RenderScales.Length - 1);" in mobile_hud,
    "sensitivity and volume controls have separate vertical positions":
        "panel.y + height * 0.675f" in mobile_hud
        and "panel.y + height * 0.725f" in mobile_hud
        and "panel.y + height * 0.775f" in mobile_hud
        and "panel.y + height * 0.825f" in mobile_hud,
    "camp survivors use detailed character rigs rather than placeholder capsules":
        "BuildCampSurvivorVisual(survivor.transform" in school_camp
        and "private void BuildCampSurvivorVisual(" in bootstrap,
    "camp survivor models include face, outfit and backpack details":
        all(part in bootstrap for part in ("Camp survivor head", "Camp survivor eye",
            "Camp survivor jacket trim", "Camp survivor backpack", "Camp survivor boot")),
    "campfire contains logs, stones and layered flame geometry":
        all(part in school_camp for part in ("Campfire timber log A", "Campfire timber log B",
            "Campfire stone ", "Campfire outer flame", "Campfire middle flame", "Campfire bright core")),
    "campfire point light does not cast real-time shadows":
        "Campfire warm light" in school_camp and "firePointLight.shadows = LightShadows.None;" in school_camp,
}
failed_settings_and_camp_checks = [name for name, passed in settings_and_camp_checks.items() if not passed]
if failed_settings_and_camp_checks:
    print("\nSETTINGS / CAMP REGRESSION CHECK FAILED:")
    for name in failed_settings_and_camp_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Settings and camp validation passed: {len(settings_and_camp_checks)} checks.")

# Guard the public stat-restoration boundary against NaN/Infinity and out-of-range values.
survival_stats_path = SOURCE_ROOT / "SurvivalStats.cs"
survival_stats = survival_stats_path.read_text(encoding="utf-8")
restore_safety_checks = {
    "restored stats reject NaN and infinity": 
        "float.IsNaN(value) || float.IsInfinity(value)" in survival_stats,
    "finite restored stats are clamped to the supported range":
        "return Mathf.Clamp(value, 0f, 100f);" in survival_stats,
    "health, hunger, thirst and stamina use safe fallback values":
        all(part in survival_stats for part in (
            "Health = ClampFinite(health, 100f);",
            "Hunger = ClampFinite(hunger, 100f);",
            "Thirst = ClampFinite(thirst, 100f);",
            "Stamina = ClampFinite(stamina, 100f);",
        )),
    "restored inventory remains bounded":
        all(part in survival_stats for part in (
            "FoodItems = Mathf.Clamp(food, 0, 99);",
            "WaterBottles = Mathf.Clamp(water, 0, 99);",
            "Medkits = Mathf.Clamp(medkits, 0, 99);",
            "AmmoBoxes = Mathf.Clamp(ammo, 0, 99);",
        )),
    "stamina recovery delay resets after restoration":
        "staminaRecoveryAt = Time.time;" in survival_stats,
}
failed_restore_safety_checks = [name for name, passed in restore_safety_checks.items() if not passed]
if failed_restore_safety_checks:
    print("\\nSURVIVAL STAT RESTORE REGRESSION CHECK FAILED:")
    for name in failed_restore_safety_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Survival stat restore validation passed: {len(restore_safety_checks)} checks.")

# Detect duplicate method signatures inside each declared type. The C# compiler
# reports these as CS0111; checking the syntax tree here prevents a repeat of
# the duplicate DrawMenuBackground regression that previously stopped Android builds.
TYPE_DECLARATIONS = {
    "class_declaration",
    "struct_declaration",
    "interface_declaration",
    "record_declaration",
    "record_struct_declaration",
}
BYREF_PARAMETER_MODIFIERS = {"ref_keyword", "out_keyword", "in_keyword"}


def named_descendants_without_nested_types(node):
    """Yield descendants while keeping each nested type in its own scope."""
    for child in node.named_children:
        if child.type in TYPE_DECLARATIONS:
            continue
        yield child
        yield from named_descendants_without_nested_types(child)


def method_signature(method, source):
    name_node = method.child_by_field_name("name")
    parameters_node = method.child_by_field_name("parameters")
    if name_node is None or parameters_node is None:
        return None

    method_name = source[name_node.start_byte:name_node.end_byte].decode("utf-8")
    type_parameters = method.child_by_field_name("type_parameters")
    generic_arity = 0
    if type_parameters is not None:
        generic_arity = sum(
            1 for child in type_parameters.named_children
            if child.type == "type_parameter"
        )

    explicit_interface = method.child_by_field_name("explicit_interface_specifier")
    interface_name = (
        source[explicit_interface.start_byte:explicit_interface.end_byte].decode("utf-8")
        if explicit_interface is not None else ""
    )

    parameter_types = []
    for parameter in parameters_node.named_children:
        if parameter.type != "parameter":
            continue
        type_node = parameter.child_by_field_name("type")
        if type_node is None:
            continue
        parameter_type = source[type_node.start_byte:type_node.end_byte].decode("utf-8")
        byref = any(child.type in BYREF_PARAMETER_MODIFIERS for child in parameter.children)
        parameter_types.append(("byref" if byref else "value", "".join(parameter_type.split())))

    return interface_name, method_name, generic_arity, tuple(parameter_types)


duplicate_method_errors = []
for source_path in files:
    source = source_path.read_bytes()
    tree = parser.parse(source)
    for node in [n for n in walk_nodes(tree.root_node) if n.type in TYPE_DECLARATIONS]:
        type_name_node = node.child_by_field_name("name")
        type_name = (
            source[type_name_node.start_byte:type_name_node.end_byte].decode("utf-8")
            if type_name_node is not None else "<unnamed type>"
        )
        signatures = {}
        for candidate in named_descendants_without_nested_types(node):
            if candidate.type != "method_declaration":
                continue
            signature = method_signature(candidate, source)
            if signature is None:
                continue
            signatures.setdefault(signature, []).append(candidate)

        for signature, declarations in signatures.items():
            if len(declarations) <= 1:
                continue
            # A partial method may have one defining declaration and one
            # implementing declaration with the same signature.
            partial_flags = [
                b"partial" in source[item.start_byte:item.child_by_field_name("name").start_byte]
                for item in declarations
            ]
            if len(declarations) == 2 and all(partial_flags):
                continue
            line_numbers = [item.start_point.row + 1 for item in declarations]
            duplicate_method_errors.append(
                (source_path.relative_to(ROOT), type_name, signature[1], line_numbers)
            )

if duplicate_method_errors:
    print("\\nDUPLICATE METHOD SIGNATURES (CS0111 RISK):")
    for path, type_name, method_name, line_numbers in duplicate_method_errors:
        print(
            f"  - {path}: {type_name}.{method_name} "
            f"declared on lines {', '.join(map(str, line_numbers))}"
        )
    sys.exit(1)

print("Duplicate method signature validation passed.")

# A resume-frame spike must not teleport the survivor through collision geometry.
resume_movement_checks = {
    "player physics delta is capped after Android resume":
        "float movementDelta = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);" in player,
    "player turning uses the capped movement delta":
        "turnSpeed * movementDelta" in player,
    "player gravity integration uses the capped movement delta":
        "verticalVelocity += Physics.gravity.y * movementDelta;" in player,
    "character controller movement uses the capped movement delta":
        "activeController.Move(velocity * movementDelta);" in player,
    "raw frame delta is not used for player translation":
        "controller.Move(velocity * Time.deltaTime)" not in player,
}
failed_resume_checks = [name for name, passed in resume_movement_checks.items() if not passed]
if failed_resume_checks:
    print("\\nANDROID RESUME MOVEMENT VALIDATION FAILED:")
    for name in failed_resume_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Android resume movement validation passed: {len(resume_movement_checks)} checks.")

# Main menu background keeps the original scene visible and adds low-cost cinematic grading.
menu_background_checks = {
    "menu background retains a warm sunset haze layer":
        "float horizonY = Screen.height * 0.56f;" in mobile_hud
        and "0.91f, 0.39f, 0.18f, 0.10f" in mobile_hud,
    "menu background uses layered dusk gradient":
        "const int duskBands = 10;" in mobile_hud
        and "0.012f + t * 0.13f" in mobile_hud,
    "menu background darkens the lower frame":
        "Screen.height - (i + 1) * bandHeight" in mobile_hud,
    "menu background has left and right edge falloff":
        "Screen.width * 0.08f" in mobile_hud
        and "Screen.width * 0.92f" in mobile_hud,
    "menu background restores GUI color after grading":
        "GUI.color = Color.white;" in mobile_hud[mobile_hud.index("private void DrawMenuBackground"):mobile_hud.index("private void DrawGameplayOverlay")],
}
failed_menu_background_checks = [name for name, passed in menu_background_checks.items() if not passed]
if failed_menu_background_checks:
    print("\\nMENU BACKGROUND VALIDATION FAILED:")
    for name in failed_menu_background_checks:
        print(f"  - {name}")
    sys.exit(1)

print(f"Menu background validation passed: {len(menu_background_checks)} checks.")

# Keep the central street readable and weathered without adding blocking colliders.
street_detail_checks = {
    "pedestrian crossing has seven worn non-blocking stripes":
        'for (int stripe = 0; stripe < 7; stripe++)' in bootstrap
        and '"Worn pedestrian crossing stripe " + stripe' in bootstrap
        and "CreateDecoration(PrimitiveType.Cube" in bootstrap,
    "road has four shallow potholes and branching cracks":
        'for (int i = 0; i < 4; i++)' in bootstrap
        and '"Road pothole " + i' in bootstrap
        and '"Road crack branch A " + i' in bootstrap
        and '"Road crack branch B " + i' in bootstrap
        and "Quaternion.Euler(0f, 11f, 0f)" in bootstrap
        and "Quaternion.Euler(0f, -24f, 0f)" in bootstrap,
    "storm drain includes a frame and five slots":
        '"Storm drain recessed frame"' in bootstrap
        and 'for (int slot = 0; slot < 5; slot++)' in bootstrap
        and '"Storm drain slot " + slot' in bootstrap,
    "roadside puddles are low-profile decorative objects":
        'for (int i = 0; i < 3; i++)' in bootstrap
        and '"Roadside rain puddle " + i' in bootstrap,
}
failed_street_detail_checks = [name for name, passed in street_detail_checks.items() if not passed]
if failed_street_detail_checks:
    print("\\nSTREET DETAIL REGRESSION CHECK FAILED:")
    for name in failed_street_detail_checks:
        print(f"  - {name}")
    sys.exit(1)

print(f"Street detail validation passed: {len(street_detail_checks)} checks.")

# Tree trunks remain solid obstacles, but foliage must not block survivors or infected.
tree_collision_checks = {
    "tree trunks retain physical collision": 'CreatePrimitive(PrimitiveType.Cylinder, "Tree trunk"' in bootstrap,
    "tree canopies are decorative and non-blocking": 'CreateDecoration(PrimitiveType.Sphere, "Tree canopy"' in bootstrap,
    "tree canopy no longer uses a solid primitive collider": 'CreatePrimitive(PrimitiveType.Sphere, "Tree canopy"' not in bootstrap,
}
failed_tree_collision_checks = [name for name, passed in tree_collision_checks.items() if not passed]
if failed_tree_collision_checks:
    print("\\nTREE COLLISION VALIDATION FAILED:")
    for name in failed_tree_collision_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Tree collision validation passed: {len(tree_collision_checks)} checks.")




# Infected melee damage must recheck visibility immediately before striking.
infected_melee_checks = {
    "melee strike requires cached player visibility":
        "if (seesPlayer && playerDistance <= 1.45f && Time.time >= attackTimer" in zombie,
    "melee strike performs a fresh line-of-sight raycast":
        "game.PlayerStats != null && HasLineOfSight(target))" in zombie,
    "line-of-sight ray ignores trigger volumes":
        "Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)" in zombie[
            zombie.index("private bool HasLineOfSight"):zombie.index("private void CacheInfectedRig")
        ] and "Physics.RaycastNonAlloc(origin, ray / distance, visionHits" in zombie,
}
failed_infected_melee_checks = [
    name for name, passed in infected_melee_checks.items() if not passed
]
if failed_infected_melee_checks:
    print("\\nINFECTED MELEE LINE-OF-SIGHT VALIDATION FAILED:")
    for name in failed_infected_melee_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected melee line-of-sight validation passed: {len(infected_melee_checks)} checks.")


# Android look-pad input must recover if a touch pointer is lost without PointerUp.
look_pad_start = mobile_hud.index("public sealed class LookPad")
look_pad = mobile_hud[look_pad_start:]
look_pad_checks = {
    "look pad polls active Android touch pointers":
        "private void Update()" in look_pad and "Input.GetTouch(i)" in look_pad,
    "look pad ignores editor mouse pointer IDs":
        "if (activePointerId < 0) return;" in look_pad,
    "look pad resets after touch end or cancellation":
        "TouchPhase.Ended || touch.phase == TouchPhase.Canceled" in look_pad,
    "look pad resets if active touch disappears":
        look_pad.count("ResetPointer();") >= 5,
    "look pad clears stale look delta on reset":
        "MobileHUD.ResetLookInput();" in look_pad[look_pad.index("private void ResetPointer"):],
}
failed_look_pad_checks = [name for name, passed in look_pad_checks.items() if not passed]
if failed_look_pad_checks:
    print("\\nMOBILE LOOK PAD RECOVERY VALIDATION FAILED:")
    for name in failed_look_pad_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Mobile look pad recovery validation passed: {len(look_pad_checks)} checks.")

# Android release configuration must stay reproducible and explicit.
android_build_path = EDITOR_ROOT / "AndroidBuild.cs"
android_build = android_build_path.read_text(encoding="utf-8")
android_build_checks = {
    "CI build uses the enabled Unity build scenes": "EditorBuildSettings.scenes" in android_build and "scene.enabled" in android_build,
    "CI build fails on missing scene assets": "Path.Combine(projectRoot, scene)" in android_build and "File.Exists(absoluteScenePath)" in android_build,
    "Android output is a standalone APK": '"LastDays-Android.apk"' in android_build and "buildAppBundle = false" in android_build,
    "Android scripting backend is IL2CPP": "ScriptingImplementation.IL2CPP" in android_build,
    "Android IL2CPP compiler uses release optimization": "Il2CppCompilerConfiguration.Release" in android_build,
    "managed stripping uses conservative low level": "ManagedStrippingLevel.Low" in android_build,
    "unused Unity engine code stripping is enabled": "PlayerSettings.stripEngineCode = true" in android_build,
    "Android package targets ARM64": "AndroidArchitecture.ARM64" in android_build,
    "Android target SDK is pinned to API 34": "targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34" in android_build,
    "Android package identifier is validated": "PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android)" in android_build and "applicationId.IndexOf('.') <= 0" in android_build,
    "Android version code must be positive": "PlayerSettings.Android.bundleVersionCode < 1" in android_build,
    "stale APK is removed before building": "if (File.Exists(outputPath))" in android_build and "File.Delete(outputPath);" in android_build,
    "successful build rejects an empty APK": "apkInfo.Length <= 0" in android_build,
    "build paths are anchored to the Unity project": "Directory.GetParent(Application.dataPath).FullName" in android_build and "Path.Combine(projectRoot, \"Build\", \"Android\")" in android_build,
    "build aborts if Android target activation fails": "if (!switchedToAndroid || EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)" in android_build,
    "Android minimum SDK remains API 26": "AndroidApiLevel26" in android_build,
    "build fails if Unity reports errors": "summary.result != BuildResult.Succeeded" in android_build,
}
failed_android_build_checks = [name for name, passed in android_build_checks.items() if not passed]
if failed_android_build_checks:
    print("\\nANDROID APK BUILD CONFIGURATION VALIDATION FAILED:")
    for name in failed_android_build_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Android APK build configuration validation passed: {len(android_build_checks)} checks.")

# The manual Android workflow must be valid YAML structure, not escaped newline text.
workflow_path = ROOT / ".github" / "workflows" / "last-days-android-apk.yml"
workflow_text = workflow_path.read_text(encoding="utf-8")
android_workflow_checks = {
    "Android workflow has a manual dispatch trigger": "workflow_dispatch:" in workflow_text,
    "Unity license preflight is a separate valid step": "- name: Check Unity license secret\\n" not in workflow_text
        and "- name: Check Unity license secret\n        shell: bash\n        env:" in workflow_text,
    "personal license preflight requires license file and account credentials":
        all(part in workflow_text for part in (
            "UNITY_LICENSE: ${{ secrets.UNITY_LICENSE }}",
            "UNITY_EMAIL: ${{ secrets.UNITY_EMAIL }}",
            "UNITY_PASSWORD: ${{ secrets.UNITY_PASSWORD }}",
            "for name in UNITY_LICENSE UNITY_EMAIL UNITY_PASSWORD;",
        )),
    "Unity builder receives personal license account credentials":
        workflow_text.count("UNITY_EMAIL: ${{ secrets.UNITY_EMAIL }}") >= 2
        and workflow_text.count("UNITY_PASSWORD: ${{ secrets.UNITY_PASSWORD }}") >= 2,
    "Unity builder does not pass unsupported androidAppBundle input":
        "androidAppBundle:" not in workflow_text,
    "Unity builder uses the pinned project editor version": "unityVersion: 2022.3.62f3" in workflow_text,
    "Android workflow calls the project's build entry point": "LastDays.Editor.AndroidBuild.PerformBuild" in workflow_text,
    "Android workflow verifies and uploads the generated APK": workflow_text.count("Build/Android/LastDays-Android.apk") >= 2
        and "actions/upload-artifact@v4" in workflow_text,
    "Android workflow checks APK archive integrity":
        "zipfile.ZipFile(apk)" in workflow_text and "archive.testzip()" in workflow_text,
    "Android workflow requires the APK manifest":
        '"AndroidManifest.xml" not in names' in workflow_text,
    "Android workflow requires ARM64 IL2CPP libraries":
        "lib/arm64-v8a/libil2cpp.so" in workflow_text
        and "lib/arm64-v8a/libunity.so" in workflow_text,
    "Android workflow verifies Unity license XML and embedded Personal serial":
        all(part in workflow_text for part in (
            "ET.fromstring(license_text)",
            'root.find(".//License")',
            'root.find(".//DeveloperData")',
            "base64.b64decode(encoded_serial, validate=True)",
            'decoded_serial[4:].decode("ascii")',
            're.fullmatch(r"[A-Z0-9]{2}(?:-[A-Z0-9]{4}){5}", serial)',
            "secret contents were not displayed",
        ))
        and 'license_text.lstrip().startswith("<")' in workflow_text
        and 'ord(char) < 32' in workflow_text,
}
failed_android_workflow_checks = [name for name, passed in android_workflow_checks.items() if not passed]
if failed_android_workflow_checks:
    print("\\nANDROID WORKFLOW VALIDATION FAILED:")
    for name in failed_android_workflow_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Android workflow validation passed: {len(android_workflow_checks)} checks.")


# All shared mobile controls must clear when Android pauses or loses focus.
mobile_lifecycle_checks = {
    "HUD clears held controls when Android pauses":
        "private void OnApplicationPause(bool paused)" in mobile_hud
        and "if (paused) ResetTouchInput();" in mobile_hud,
    "HUD clears held controls when Android loses focus":
        "private void OnApplicationFocus(bool hasFocus)" in mobile_hud
        and "if (!hasFocus) ResetTouchInput();" in mobile_hud,
    "shared reset clears movement sprint sneak and look":
        all(part in mobile_hud[mobile_hud.index("private static void ResetTouchInput"):mobile_hud.index("public void Build")]
            for part in ("MoveInput = Vector2.zero;", "SprintHeld = false;", "SneakHeld = false;", "lookDelta = Vector2.zero;")),
}
failed_mobile_lifecycle_checks = [
    name for name, passed in mobile_lifecycle_checks.items() if not passed
]
if failed_mobile_lifecycle_checks:
    print("\\nMOBILE LIFECYCLE INPUT VALIDATION FAILED:")
    for name in failed_mobile_lifecycle_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Mobile lifecycle input validation passed: {len(mobile_lifecycle_checks)} checks.")


# Survival simulation must be resilient to long Android resume frames and invalid tuning.
survival_path = SOURCE_ROOT / "SurvivalStats.cs"
survival = survival_path.read_text(encoding="utf-8")
survival_checks = {
    "survival update caps unusually large frame delta": "float delta = Mathf.Clamp(Time.deltaTime, 0f, 0.1f);" in survival,
    "hunger, thirst and starvation damage use the capped delta": all(
        expr in survival for expr in (
            "Hunger - 0.045f * delta", "Thirst - 0.075f * delta",
            "Health - 1.4f * delta",
        )
    ),
    "stamina drain and recovery use the capped delta":
        "Stamina - 18f * delta" in survival and "Stamina + 14f * delta" in survival,
    "stamina recovery delay rejects NaN and infinity":
        "float.IsNaN(staminaRecoveryDelay)" in survival
        and "float.IsInfinity(staminaRecoveryDelay)" in survival,
    "stamina recovery delay is bounded": "Mathf.Clamp(staminaRecoveryDelay, 0f, 10f)" in survival,
}
failed_survival_checks = [name for name, passed in survival_checks.items() if not passed]
if failed_survival_checks:
    print("\\nSURVIVAL RESUME SAFETY VALIDATION FAILED:")
    for name in failed_survival_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Survival resume safety validation passed: {len(survival_checks)} checks.")


# Android resume must not let infected SimpleMove consume a long suspended frame.
zombie_resume_checks = {
    "infected pause state is tracked": "private bool applicationPaused;" in zombie,
    "infected skip movement while app is paused or unfocused": "if (applicationPaused || applicationUnfocused) return;" in zombie,
    "infected get two grace frames after resume": "if (hasFocus) resumeGraceFrames = 2;" in zombie
        and "if (!paused) resumeGraceFrames = 2;" in zombie,
    "infected resume grace skips all CharacterController movement": (
        "resumeGraceFrames--;" in zombie
        and "return;" in zombie[
            zombie.index("if (resumeGraceFrames > 0)"):
            zombie.index("// Clamp visual and steering time", zombie.index("if (resumeGraceFrames > 0)"))
        ]
        and "SimpleMove(" not in zombie[
            zombie.index("if (resumeGraceFrames > 0)"):
            zombie.index("// Clamp visual and steering time", zombie.index("if (resumeGraceFrames > 0)"))
        ]
    ),
    "infected rotation and knockback use bounded frame delta":
        "float frameDelta = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);" in zombie
        and "5f * frameDelta" in zombie
        and "Mathf.Clamp01(frameDelta * 7f)" in zombie,
    "infected limb animation uses bounded frame delta":
        "UpdateInfectedAnimation(chasing, distance, frameDelta);" in zombie
        and "private void UpdateInfectedAnimation(bool chasing, float distance, float frameDelta)" in zombie
        and "animationPhase += frameDelta * speed" in zombie
        and "Mathf.MoveTowards(animationPhase, 0f, frameDelta * 4f)" in zombie,
}
failed_zombie_resume_checks = [
    name for name, passed in zombie_resume_checks.items() if not passed
]
if failed_zombie_resume_checks:
    print("\\nINFECTED ANDROID RESUME VALIDATION FAILED:")
    for name in failed_zombie_resume_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected Android resume validation passed: {len(zombie_resume_checks)} checks.")

# Every infected movement path must share one manually capped physics step.
zombie_movement_checks = {
    "infected AI no longer calls uncapped CharacterController.SimpleMove":
        "controller.SimpleMove(" not in zombie,
    "infected movement helper clamps its own frame delta":
        "private void MoveInfected(Vector3 horizontalVelocity, float frameDelta)" in zombie
        and "float delta = Mathf.Clamp(frameDelta, 0f, 0.05f);" in zombie,
    "infected gravity and displacement use the capped delta":
        "verticalVelocity += Physics.gravity.y * delta;" in zombie
        and "controller.Move(movement * delta);" in zombie,
    "infected pursuit and knockback use the shared movement helper":
        "MoveInfected(knockbackVelocity, frameDelta);" in zombie
        and "MoveInfected(direction * moveSpeed, frameDelta);" in zombie,
    "infected idle and wandering use the shared movement helper":
        "MoveInfected(Vector3.zero, frameDelta);" in zombie
        and "MoveInfected(direction * 0.52f, frameDelta);" in zombie
        and "private void Wander(float frameDelta)" in zombie
        and "Wander(frameDelta);" in zombie,
    "infected movement sanitizes vertical velocity":
        "float.IsNaN(verticalVelocity)" in zombie
        and "float.IsInfinity(verticalVelocity)" in zombie
        and "Mathf.Clamp(verticalVelocity, -25f, 10f)" in zombie,
}
failed_zombie_movement_checks = [
    name for name, passed in zombie_movement_checks.items() if not passed
]
if failed_zombie_movement_checks:
    print("\\nINFECTED CAPPED MOVEMENT VALIDATION FAILED:")
    for name in failed_zombie_movement_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected capped movement validation passed: {len(zombie_movement_checks)} checks.")

# Player camera and animation smoothing also use bounded deltas after Android resume.
camera_method_start = player.index("private void UpdateCamera()")
camera_method_end = player.index("private bool HasMeleeLineOfSight", camera_method_start)
camera_method = player[camera_method_start:camera_method_end]

player_visual_delta_checks = {
    "player attack cooldown uses bounded movement delta":
        "attackCooldown - movementDelta" in player,
    "player locomotion animation delta is capped":
        "float animationDelta = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);" in player
        and "animationPhase += animationDelta" in player,
    "player attack animation delta is capped":
        "attackAnimationTimer - animationDelta" in player,
    "both isometric and third-person camera smoothing use the capped delta":
        "float cameraDelta = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);" in camera_method
        and camera_method.count("Mathf.Infinity, cameraDelta)") == 2
        and camera_method.count("Mathf.Exp(-12f * cameraDelta)") == 2
        and "Mathf.Infinity, Time.deltaTime)" not in camera_method
        and "Mathf.Exp(-12f * Time.deltaTime)" not in camera_method,
}
failed_player_visual_delta_checks = [
    name for name, passed in player_visual_delta_checks.items() if not passed
]
if failed_player_visual_delta_checks:
    print("\\nPLAYER RESUME VISUAL VALIDATION FAILED:")
    for name in failed_player_visual_delta_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Player resume visual validation passed: {len(player_visual_delta_checks)} checks.")


# Touch look input is a public boundary: malformed or accumulated pointer deltas
# must never inject NaN into camera rotation or create a one-frame camera snap.
look_input_checks = {
    "look input rejects NaN and infinity":
        "float.IsNaN(value.x)" in mobile_hud and "float.IsInfinity(value.x)" in mobile_hud
        and "float.IsNaN(value.y)" in mobile_hud and "float.IsInfinity(value.y)" in mobile_hud,
    "look input clamps accumulated pointer movement":
        "Vector2.ClampMagnitude(lookDelta + value, 120f)" in mobile_hud,
    "look input no longer adds raw pointer deltas":
        "public static void AddLook(Vector2 value) { lookDelta += value; }" not in mobile_hud,
}
failed_look_input_checks = [name for name, passed in look_input_checks.items() if not passed]
if failed_look_input_checks:
    print("\\nMOBILE LOOK INPUT VALIDATION FAILED:")
    for name in failed_look_input_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Mobile look input validation passed: {len(look_input_checks)} checks.")


# Virtual joystick vectors are also an input boundary. Invalid values must
# clear movement instead of reaching CharacterController.Move as NaN.
move_input_checks = {
    "joystick movement rejects NaN and infinity":
        "float.IsNaN(value.x)" in mobile_hud and "float.IsInfinity(value.x)" in mobile_hud
        and "float.IsNaN(value.y)" in mobile_hud and "float.IsInfinity(value.y)" in mobile_hud,
    "invalid joystick movement resets to neutral":
        "MoveInput = Vector2.zero;" in mobile_hud and "return;" in mobile_hud,
    "valid joystick movement remains magnitude-clamped":
        "MoveInput = Vector2.ClampMagnitude(value, 1f);" in mobile_hud,
    "unsafe direct joystick assignment is removed":
        "public static void SetMove(Vector2 value) { MoveInput = Vector2.ClampMagnitude(value, 1f); }" not in mobile_hud,
}
failed_move_input_checks = [name for name, passed in move_input_checks.items() if not passed]
if failed_move_input_checks:
    print("\\nMOBILE MOVEMENT INPUT VALIDATION FAILED:")
    for name in failed_move_input_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Mobile movement input validation passed: {len(move_input_checks)} checks.")

# Melee overlap queries must not silently lose targets in dense crowds or
# accidentally treat trigger volumes as physical hit candidates.
melee_overlap_checks = {
    "melee overlap buffer can grow to a larger limit when the result set is saturated":
        "private static Collider[] attackHits = new Collider[16];" in player
        and "while (count == attackHits.Length && attackHits.Length < 256)" in player,
    "melee attack refuses to select a target from a still-saturated maximum buffer":
        "if (count == attackHits.Length && attackHits.Length >= 256)" in player
        and player.index("if (count == attackHits.Length && attackHits.Length >= 256)")
        < player.index("return count;", player.index("if (count == attackHits.Length && attackHits.Length >= 256)")),
    "melee overlap retries after growing the reusable buffer":
        "System.Array.Resize(ref attackHits, attackHits.Length * 2);" in player
        and player.count("Physics.OverlapSphereNonAlloc(origin, radius, attackHits,") >= 2,
    "melee overlap ignores trigger-only colliders":
        player.count("QueryTriggerInteraction.Ignore") >= 2,
    "melee attack clears the reusable collider buffer":
        "for (int i = 0; i < attackHits.Length; i++) attackHits[i] = null;" in player,
    "melee attack uses the resilient overlap collector":
        "int hitCount = CollectAttackHits(origin, overlapRadius);" in player,
}
failed_melee_overlap_checks = [
    name for name, passed in melee_overlap_checks.items() if not passed
]
if failed_melee_overlap_checks:
    print("\\nMELEE OVERLAP VALIDATION FAILED:")
    for name in failed_melee_overlap_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Melee overlap validation passed: {len(melee_overlap_checks)} checks.")

# Crowd separation must see the full local group instead of silently truncating
# at the original 12-collider allocation when a horde becomes dense.
crowd_buffer_checks = {
    "infected neighbour buffer can grow":
        "private Collider[] nearbyInfected = new Collider[12];" in zombie
        and "while (count == nearbyInfected.Length && nearbyInfected.Length < 256)" in zombie,
    "crowd overlap retries with a larger reusable buffer":
        "System.Array.Resize(ref nearbyInfected, nearbyInfected.Length * 2);" in zombie
        and zombie.count("Physics.OverlapSphereNonAlloc(center, radius, nearbyInfected,") >= 2,
    "crowd separation uses the resilient overlap collector":
        "int count = CollectNearbyInfected(" in zombie
        and "private int CollectNearbyInfected(Vector3 center, float radius)" in zombie,
    "crowd query ignores trigger-only colliders":
        zombie.count("QueryTriggerInteraction.Ignore") >= 3,
}
failed_crowd_buffer_checks = [
    name for name, passed in crowd_buffer_checks.items() if not passed
]
if failed_crowd_buffer_checks:
    print("\\nINFECTED CROWD BUFFER VALIDATION FAILED:")
    for name in failed_crowd_buffer_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected crowd buffer validation passed: {len(crowd_buffer_checks)} checks.")

# Obstacle sphere casts must retry when dense interiors saturate the hit buffer.
obstacle_buffer_checks = {
    "infected obstacle hit buffer is reusable and expandable":
        "private RaycastHit[] obstacleHits = new RaycastHit[8];" in zombie
        and "while (count == obstacleHits.Length && obstacleHits.Length < 64)" in zombie,
    "obstacle probes retry after growing the hit buffer":
        "System.Array.Resize(ref obstacleHits, obstacleHits.Length * 2);" in zombie
        and zombie.count("Physics.SphereCastNonAlloc(origin, radius, direction, obstacleHits,") >= 2,
    "obstacle retry preserves trigger filtering":
        zombie.count("QueryTriggerInteraction.Ignore") >= 4,
    "obstacle steering treats a still-saturated maximum buffer as blocked":
        "if (count == obstacleHits.Length && obstacleHits.Length >= 64)" in zombie
        and "nearestHit.distance = 0f;" in zombie
        and "return true;" in zombie[
            zombie.index("if (count == obstacleHits.Length && obstacleHits.Length >= 64)"):
            zombie.index("float nearestDistance = float.PositiveInfinity;", zombie.index("private bool TryGetObstacleHit"))],
}
failed_obstacle_buffer_checks = [
    name for name, passed in obstacle_buffer_checks.items() if not passed
]
if failed_obstacle_buffer_checks:
    print("\\nINFECTED OBSTACLE BUFFER VALIDATION FAILED:")
    for name in failed_obstacle_buffer_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected obstacle buffer validation passed: {len(obstacle_buffer_checks)} checks.")

# Infected health and incoming damage must stay finite and bounded.
infected_damage_checks = {
    "infected health is sanitized before applying damage":
        "health = SafeFiniteClamp(health, 0f, 500f, 70f);" in zombie,
    "incoming damage rejects invalid values before subtraction":
        zombie.index("if (health <= 0f || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;")
        < zombie.index("health = Mathf.Max(0f, health - Mathf.Clamp(amount, 0f, 500f));"),
    "infected health cannot become negative or overflow from oversized damage":
        "Mathf.Max(0f, health - Mathf.Clamp(amount, 0f, 500f))" in zombie,
}
failed_infected_damage_checks = [
    name for name, passed in infected_damage_checks.items() if not passed
]
if failed_infected_damage_checks:
    print("\\nINFECTED DAMAGE VALIDATION FAILED:")
    for name in failed_infected_damage_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected damage validation passed: {len(infected_damage_checks)} checks.")

# Player movement must stop safely when Unity tears down the scene or controller.
player_update_start = player_controller.index("private void Update()")
player_update_end = player_controller.index("private void ", player_update_start + 30)
player_update_method = player_controller[player_update_start:player_update_end]
player_scene_guard_checks = {
    "player caches and validates the bootstrap before use":
        "GameBootstrap bootstrap = GameBootstrap.Instance;" in player_update_method
        and "if (bootstrap == null || bootstrap.IsGameOver) return;" in player_update_method,
    "player caches and validates an active character controller":
        "CharacterController activeController = controller;" in player_update_method
        and "activeController == null" in player_update_method
        and "!activeController.gameObject.activeInHierarchy" in player_update_method,
    "player uses the cached bootstrap for stats and noise":
        "SurvivalStats stats = bootstrap.PlayerStats;" in player_update_method
        and "bootstrap.EmitNoise(" in player_update_method
        and "GameBootstrap.Instance.EmitNoise(" not in player_update_method,
    "player movement uses the validated controller reference":
        "activeController.isGrounded" in player_update_method
        and "activeController.Move(" in player_update_method
        and "controller.Move(" not in player_update_method,
}
failed_player_scene_guard_checks = [
    name for name, passed in player_scene_guard_checks.items() if not passed
]
if failed_player_scene_guard_checks:
    print("\\nPLAYER SCENE GUARD VALIDATION FAILED:")
    for name in failed_player_scene_guard_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Player scene guard validation passed: {len(player_scene_guard_checks)} checks.")

# Live survivor stats must be repaired to finite bounds before gameplay uses them.
survival_stat_checks = {
    "live update sanitizes health hunger thirst and stamina":
        all(f"{stat} = ClampFinite({stat}, 100f);" in survival_stats
            for stat in ("Health", "Hunger", "Thirst", "Stamina")),
    "live stat sanitization runs before the dead-player early return":
        survival_stats.index("Health = ClampFinite(Health, 100f);")
        < survival_stats.index("if (Health <= 0f) return;"),
    "stamina sprint lookup uses a single cached game and player reference":
        "GameBootstrap game = GameBootstrap.Instance;" in survival_stats
        and "PlayerController player = game != null ? game.Player : null;" in survival_stats
        and "bool isActuallySprinting = player != null && player.IsSprinting;" in survival_stats,
    "incoming survivor damage sanitizes health before arithmetic":
        survival_stats.index("Health = ClampFinite(Health, 100f);", survival_stats.index("public void TakeDamage"))
        < survival_stats.index("Health - Mathf.Clamp(amount, 0f, 500f)", survival_stats.index("public void TakeDamage")),
    "survivor damage remains nonnegative and capped":
        "Mathf.Max(0f, Health - Mathf.Clamp(amount, 0f, 500f))" in survival_stats,
    "sprint eligibility rejects invalid stamina":
        "!float.IsNaN(Stamina)" in survival_stats
        and "!float.IsInfinity(Stamina)" in survival_stats
        and "Stamina > 1f" in survival_stats,
}
failed_survival_stat_checks = [
    name for name, passed in survival_stat_checks.items() if not passed
]
if failed_survival_stat_checks:
    print("\\nSURVIVAL STAT VALIDATION FAILED:")
    for name in failed_survival_stat_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Survival stat validation passed: {len(survival_stat_checks)} checks.")

# The new-game path must validate dependencies before destructive world rebuilds
# and expose the exact subsystem/object that fails during session creation.
session_start_at = bootstrap.index("public void StartNewGame(bool freeRoam)")
session_end_at = bootstrap.index("private System.Collections.IEnumerator PlayOpeningPrologue()", session_start_at)
session_start_method = bootstrap[session_start_at:session_end_at]
runtime_rebuild_at = bootstrap.index("private void RebuildRuntimeEntities()")
runtime_rebuild_end = bootstrap.index("\n        }", runtime_rebuild_at) + len("\n        }")
runtime_rebuild_method = bootstrap[runtime_rebuild_at:runtime_rebuild_end]
session_start_checks = {
    "new game validates world, player and survival stats before resetting state":
        'LastSessionStartStage = "проверка персонажа и игрового мира";' in session_start_method
        and session_start_method.index('LastSessionStartStage = "проверка персонажа и игрового мира";')
        < session_start_method.index("ClearPersistentWorldState();")
        and "if (!WorldReady || Player == null || PlayerStats == null || worldRoot == null)" in session_start_method,
    "new game reports separate runtime entity rebuild stages":
        all(part in runtime_rebuild_method for part in (
            'LastSessionStartStage = "создание корней объектов мира";',
            'LastSessionStartStage = "создание заражённых";',
            'LastSessionStartStage = "создание припасов";',
            'LastSessionStartStage = "создание поисковых контейнеров";',
        )),
    "runtime rebuild reports the failing infected, pickup or container":
        all(part in bootstrap for part in (
            'LastSessionStartStage = "создание заражённого №" + (variant + 1);',
            'LastSessionStartStage = "создание припаса «" + label + "»";',
            'LastSessionStartStage = "создание контейнера «" + label + "»";',
        )),
    "mobile startup error displays the last known world-creation stage":
        "bootstrap.LastSessionStartStage" in mobile_hud
        and "ShowStartFailure(exception, failureStage);" in mobile_hud,
    "character profile is saved once inside the guarded start flow":
        "SaveCharacterProfile();" not in character_draw
        and mobile_hud[mobile_hud.index("private void StartGame(bool freeRoam)"):
                      mobile_hud.index("private System.Collections.IEnumerator CompleteStartGame")].count("SaveCharacterProfile();") == 1,
    "new-game stage is cleared only after the save completes":
        'LastSessionStartStage = "сохранение новой сессии";' in session_start_method
        and 'SaveGame();\n            LastSessionStartStage = "";' in session_start_method,
}
failed_session_start_checks = [
    name for name, passed in session_start_checks.items() if not passed
]
if failed_session_start_checks:
    print("\\nSESSION START DIAGNOSTICS VALIDATION FAILED:")
    for name in failed_session_start_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Session start diagnostics validation passed: {len(session_start_checks)} checks.")

# HUD presentation must remain safe while the canvas is only partially available.
hud_update_start = mobile_hud.index("private void Update()")
hud_update_end = mobile_hud.index("public void SetSubtitle", hud_update_start)
hud_update_method = mobile_hud[hud_update_start:hud_update_end]
hud_refresh_checks = {
    "HUD status refresh is throttled independently of per-frame safe-area tracking":
        "UpdateGameplaySafeArea();" in hud_update_method
        and "if (Time.unscaledTime < nextStatusRefreshAt) return;" in hud_update_method
        and "nextStatusRefreshAt = Time.unscaledTime + 0.1f;" in hud_update_method,
    "character preview remains frame-responsive before the status refresh throttle":
        hud_update_method.index("characterPreviewRoot.transform.Rotate") <
        hud_update_method.index("if (Time.unscaledTime < nextStatusRefreshAt) return;"),
}
failed_hud_refresh_checks = [
    name for name, passed in hud_refresh_checks.items() if not passed
]
if failed_hud_refresh_checks:
    print("\\nHUD REFRESH VALIDATION FAILED:")
    for name in failed_hud_refresh_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"HUD refresh validation passed: {len(hud_refresh_checks)} checks.")

hud_partial_init_checks = {
    "HUD caches the game bootstrap once instead of repeatedly dereferencing the singleton":
        hud_update_method.count("GameBootstrap.Instance") == 1
        and "GameBootstrap bootstrap = GameBootstrap.Instance;" in hud_update_method,
    "HUD keeps surviving widgets working when the status widget is missing":
        "if (statusText != null)" in hud_update_method
        and hud_update_method.index("if (statusText != null)") < hud_update_method.index("statusText.text ="),
    "HUD never writes the objective without checking its widget":
        "if (objectiveText != null)" in hud_update_method
        and hud_update_method.index("if (objectiveText != null)") < hud_update_method.index("objectiveText.text ="),
    "HUD uses a cached player reference for navigation and camera labels":
        "PlayerController player = bootstrap.Player;" in hud_update_method
        and "if (cameraModeLabel != null && player != null)" in hud_update_method,
    "HUD updates optional inventory and control labels independently":
        all(f"if ({name} != null" in hud_update_method for name in (
            "sprintLabel", "stealthLabel", "foodLabel", "waterLabel", "medkitLabel", "cameraModeLabel"
        )),
}
failed_hud_partial_init_checks = [
    name for name, passed in hud_partial_init_checks.items() if not passed
]
if failed_hud_partial_init_checks:
    print("\\nPARTIAL HUD INITIALIZATION VALIDATION FAILED:")
    for name in failed_hud_partial_init_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Partial HUD initialization validation passed: {len(hud_partial_init_checks)} checks.")

# A multi-collider infected rig must contribute only one crowd-separation neighbour.
crowd_dedup_checks = {
    "crowd steering uses a reusable unique-actor buffer":
        "private ZombieAI[] nearbyInfectedActors = new ZombieAI[12];" in zombie
        and "System.Array.Resize(ref nearbyInfectedActors, count);" in zombie,
    "crowd steering resolves each collider once and deduplicates actors":
        "ZombieAI other = nearby.GetComponentInParent<ZombieAI>();" in zombie
        and "nearbyInfectedActors[previousIndex] == other" in zombie
        and "previous.GetComponentInParent<ZombieAI>()" not in zombie,
    "inactive infected actors are excluded from crowd steering":
        "!other.isActiveAndEnabled" in zombie
        and "!other.gameObject.activeInHierarchy" in zombie,
    "duplicate infected colliders are skipped before separation force is added":
        zombie.index("if (alreadyCounted) continue;") < zombie.index("separation += away.normalized / Mathf.Max(0.25f, distanceSqr);"),
}
failed_crowd_dedup_checks = [
    name for name, passed in crowd_dedup_checks.items() if not passed
]
if failed_crowd_dedup_checks:
    print("\\nINFECTED CROWD DEDUPLICATION VALIDATION FAILED:")
    for name in failed_crowd_dedup_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected crowd deduplication validation passed: {len(crowd_dedup_checks)} checks.")




# Android display cutouts must not cover the main menu or survivor editor.
safe_area_checks = {
    "safe-area helper rejects NaN and infinity in every rectangle component":
        all(f"float.IsNaN(safeArea.{field})" in mobile_hud and
            f"float.IsInfinity(safeArea.{field})" in mobile_hud
            for field in ("x", "y", "width", "height")),
    "safe-area bounds are clamped to the current display":
        all(f"Mathf.Clamp(safeArea.{edge}, 0f, screen{axis})" in mobile_hud
            for edge, axis in (("xMin", "Width"), ("yMin", "Height"),
                               ("xMax", "Width"), ("yMax", "Height"))),
    "invalid or collapsed safe areas fall back to the full display":
        mobile_hud.count("return new Rect(0f, 0f, screenWidth, screenHeight);") >= 2
        and "if (xMax <= xMin || yMax <= yMin)" in mobile_hud
        and "return Rect.MinMaxRect(xMin, yMin, xMax, yMax);" in mobile_hud,
    "main menu panel is positioned and sized from the safe area":
        "Rect safeArea = GetSafeAreaRect();" in mobile_hud[
            mobile_hud.index("private void DrawMainMenu(bool showGameOver)"):
            mobile_hud.index("private void DrawCharacterEditor()")
        ]
        and "safeArea.x + safeArea.width * 0.035f" in mobile_hud,
    "survivor editor is centered and sized inside the safe area":
        "Rect safeArea = GetSafeAreaRect();" in mobile_hud[
            mobile_hud.index("private void DrawCharacterEditor()"):
            mobile_hud.index("private void RandomizeAppearance()")
        ]
        and "safeArea.y + (safeArea.height - height) * 0.5f" in mobile_hud,
}
failed_safe_area_checks = [name for name, passed in safe_area_checks.items() if not passed]
if failed_safe_area_checks:
    print("\\nANDROID SAFE-AREA VALIDATION FAILED:")
    for name in failed_safe_area_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Android safe-area validation passed: {len(safe_area_checks)} checks.")

# Gameplay controls must share a responsive safe-area container, not the full display.
gameplay_safe_area_checks = {
    "gameplay HUD creates a dedicated safe-area container before building controls":
        "CreateGameplaySafeAreaRoot(canvas.transform);" in mobile_hud
        and "private RectTransform gameplaySafeAreaRoot;" in mobile_hud,
    "status objective subtitles joystick and action buttons are parented to safe area":
        all(f"MakeText(gameplaySafeAreaRoot," in mobile_hud for _ in range(1))
        and "MakePanel(gameplaySafeAreaRoot," in mobile_hud
        and "MakeButton(gameplaySafeAreaRoot," in mobile_hud
        and "MakeLookPad(gameplaySafeAreaRoot);" in mobile_hud,
    "safe-area anchors are normalized against current screen dimensions":
        "safeArea.xMin / screenWidth" in mobile_hud
        and "safeArea.yMin / screenHeight" in mobile_hud
        and "safeArea.xMax / screenWidth" in mobile_hud
        and "safeArea.yMax / screenHeight" in mobile_hud,
    "gameplay safe area refreshes after orientation or cutout changes":
        "UpdateGameplaySafeArea();" in mobile_hud
        and "appliedSafeAreaScreenWidth == Screen.width" in mobile_hud
        and "appliedSafeAreaScreenHeight == Screen.height" in mobile_hud,
    "invalid normalized anchors fall back to the full display":
        "if (max.x <= min.x || max.y <= min.y)" in mobile_hud
        and "min = Vector2.zero;" in mobile_hud
        and "max = Vector2.one;" in mobile_hud,
}
failed_gameplay_safe_area_checks = [
    name for name, passed in gameplay_safe_area_checks.items() if not passed
]
if failed_gameplay_safe_area_checks:
    print("\\nGAMEPLAY SAFE-AREA VALIDATION FAILED:")
    for name in failed_gameplay_safe_area_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Gameplay safe-area validation passed: {len(gameplay_safe_area_checks)} checks.")



# The gameplay HUD should remain readable at real Game View and mobile scales.
hud_presentation_checks = {
    "gameplay HUD prefers modern system fonts with platform fallbacks":
        'new[] { "Segoe UI", "Roboto", "Noto Sans", "Arial" }' in mobile_hud,
    "status and objective use translucent rounded panels and a restrained accent":
        '"Status Panel"' in mobile_hud and '"Objective Panel"' in mobile_hud
        and "new Vector2(436, 196)" in mobile_hud
        and "new Vector2(840, 96)" in mobile_hud
        and "Status Accent" in mobile_hud
        and "Keep the accent above its panel background but below the status text." in mobile_hud
        and "statusAccent.SetAsFirstSibling();" not in mobile_hud,
    "objective panel is fully inset from the top edge":
        "new Vector2(0, -58), new Vector2(840, 96)" in mobile_hud
        and "new Vector2(0, -16), new Vector2(800, 78)" in mobile_hud,
    "status is readable with a concise five-row layout":
        'new Vector2(400, 158), 25, TextAnchor.UpperLeft' in mobile_hud
        and 'УБИЙСТВА  {bootstrap.Kills}   •   ПАТРОНЫ' in mobile_hud,
    "action controls retain practical tap targets rather than becoming tiny":
        'new Vector2(184, 112)' in mobile_hud
        and 'new Vector2(146, 86)' in mobile_hud
        and 'new Vector2(132, 72)' in mobile_hud
        and 'new Vector2(136, 72)' in mobile_hud,
    "button labels shrink to fit and cannot intercept button pointer events":
        "text.resizeTextForBestFit = true;" in mobile_hud
        and "text.resizeTextMinSize = Mathf.Max(10, fontSize - 4);" in mobile_hud
        and "text.raycastTarget = false;" in mobile_hud,
    "HUD panels use a generated sliced rounded sprite with cleanup":
        "private Sprite hudPanelSprite;" in mobile_hud
        and "private Texture2D hudPanelTexture;" in mobile_hud
        and "private void EnsureHudPanelSprite()" in mobile_hud
        and "image.type = Image.Type.Sliced;" in mobile_hud
        and "Destroy(hudPanelSprite);" in mobile_hud
        and "Destroy(hudPanelTexture);" in mobile_hud,
    "joystick owns the circle sprite and texture fields it uses":
        "private Texture2D circleTexture;" in mobile_hud
        and "private Sprite circleSprite;" in mobile_hud
        and "private void EnsureCircleSprite()" in mobile_hud
        and "backgroundImage.sprite = circleSprite;" in mobile_hud
        and "image.sprite = circleSprite;" in mobile_hud
        and "knob.sizeDelta = new Vector2(86, 86);" in mobile_hud,
    "gameplay overlay uses readable shared typography with styled backgrounds":
        all(f"private GUIStyle {name};" in mobile_hud for name in (
            "gameplayButtonStyle", "gameplayLabelStyle", "gameplayHeadingStyle", "gameplayMapTitleStyle"
        ))
        and "private void EnsureGameplayGuiStyles(float scale)" in mobile_hud
        and "gameplayButtonStyle.normal.background = hudPanelTexture;" in mobile_hud
        and "gameplayButtonStyle.border = new RectOffset(15, 15, 15, 15);" in mobile_hud,
    "map and toolbar positions are calculated from the safe area":
        "Rect safeArea = GetSafeAreaRect();" in mobile_hud[
            mobile_hud.index("private void DrawGameplayOverlay"):
            mobile_hud.index("private void DrawGraphicsSettings")
        ]
        and "float right = safeArea.xMax - 16f * scale;" in mobile_hud
        and "float safeTop = Screen.height - safeArea.yMax;" in mobile_hud,
    "map toolbar has readable button dimensions and a dedicated camera toggle":
        "float mapWidth = Mathf.Min(226f * scale, safeArea.width * 0.28f);" in mobile_hud
        and "float cameraWidth = 116f * scale;" in mobile_hud
        and 'DrawHudButton(cameraButton, cameraLabel' in mobile_hud
        and 'string cameraLabel = player != null && player.IsIsometric ? "ИЗОМЕТРИЯ" : "3D КАМЕРА";' in mobile_hud,
    "inventory panel scales to available safe area and uses the same text hierarchy":
        "float panelWidth = Mathf.Min(safeArea.width * 0.84f, 470f * scale);" in mobile_hud
        and "gameplayHeadingStyle" in mobile_hud
        and "gameplayLabelStyle" in mobile_hud,
    "sprint and stealth button labels remain localized in gameplay updates":
        'sprintLabel.text = SprintHeld ? "БЕГ ВКЛ." : "БЕГ";' in mobile_hud
        and 'stealthLabel.text = SneakHeld ? "СКРЫТНО ✓" : "ТИШЕ";' in mobile_hud
        and 'SprintHeld ? "WALK" : "RUN"' not in mobile_hud,
}
failed_hud_presentation_checks = [
    name for name, passed in hud_presentation_checks.items() if not passed
]
if failed_hud_presentation_checks:
    print("\\nGAMEPLAY HUD PRESENTATION VALIDATION FAILED:")
    for name in failed_hud_presentation_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Gameplay HUD presentation validation passed: {len(hud_presentation_checks)} checks.")

# The graphics/settings dialog must remain inside validated device cutout insets.
graphics_settings_method = mobile_hud[
    mobile_hud.index("private void DrawGraphicsSettings"):
    mobile_hud.index("private void ApplyGraphicsSettings")
]
graphics_settings_safe_area_checks = {
    "settings dialog reads the validated mobile safe area":
        "Rect safeArea = GetSafeAreaRect();" in graphics_settings_method,
    "settings dialog dimensions are constrained by available safe-area dimensions":
        "safeArea.width * 0.92f" in graphics_settings_method
        and "safeArea.height * 0.88f" in graphics_settings_method,
    "settings dialog is centered inside the safe area rather than the full display":
        "safeArea.x + (safeArea.width - width) * 0.5f" in graphics_settings_method
        and "safeArea.y + (safeArea.height - height) * 0.5f" in graphics_settings_method
        and "Screen.width" not in graphics_settings_method,
}
failed_graphics_settings_safe_area_checks = [
    name for name, passed in graphics_settings_safe_area_checks.items() if not passed
]
if failed_graphics_settings_safe_area_checks:
    print("\\nGRAPHICS SETTINGS SAFE-AREA VALIDATION FAILED:")
    for name in failed_graphics_settings_safe_area_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Graphics settings safe-area validation passed: {len(graphics_settings_safe_area_checks)} checks.")




# The character editor preview is a real isolated 3D render, not a 2D portrait.
preview3d_checks = {
    "editor owns a dedicated preview camera and render texture":
        "private Camera characterPreviewCamera;" in mobile_hud
        and "private RenderTexture characterPreviewTexture;" in mobile_hud
        and "new RenderTexture(256, 384, 16, RenderTextureFormat.ARGB32)" in mobile_hud,
    "preview camera renders only the isolated preview layer":
        "private const int CharacterPreviewLayer = 31;" in mobile_hud
        and "characterPreviewCamera.cullingMask = 1 << CharacterPreviewLayer;" in mobile_hud,
    "preview model rebuilds when any appearance selection changes":
        "private void EnsureCharacterPreview()" in mobile_hud
        and all(f"signature = signature * 31 + {name}Index;" in mobile_hud for name in (
            "hairStyle", "hairColor", "jacketColor", "pantsColor"
        )),
    "preview includes selected skin hair jacket and pants colours":
        all(f"CreatePreviewMaterial({name}[" in mobile_hud for name in (
            "skin", "hair", "jacket", "pants"
        )),
    "preview model rotates while the editor is open":
        "characterPreviewRoot.transform.Rotate(0f, 22f * Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f)" in mobile_hud,
    "preview geometry has no active colliders":
        "Collider collider = part.GetComponent<Collider>();" in mobile_hud
        and "if (collider != null) Destroy(collider);" in mobile_hud,
    "preview camera render texture and materials are released with the HUD":
        "characterPreviewTexture.Release();" in mobile_hud
        and "Destroy(characterPreviewCamera.gameObject);" in mobile_hud
        and "Destroy(characterPreviewMaterials[i]);" in mobile_hud,
    "editor no longer draws the flat portrait as its primary preview":
        "DrawPortraitShape(" not in mobile_hud[
            mobile_hud.index("private void DrawCharacterPreview"):
            mobile_hud.index("private void EnsureCharacterPreview")
        ]
        and "GUI.DrawTexture(" in mobile_hud[
            mobile_hud.index("private void DrawCharacterPreview"):
            mobile_hud.index("private void EnsureCharacterPreview")
        ],
    "preview renders only during GUI repaint and owns its preview light":
        "if (Event.current.type == EventType.Repaint)" in mobile_hud
        and "lightObject.transform.SetParent(cameraObject.transform, false);" in mobile_hud,
    "preview checks render-texture support and allocation before drawing":
        "SystemInfo.supportsRenderTextures" in mobile_hud
        and "previewTexture.Create() && previewTexture.IsCreated()" in mobile_hud
        and "characterPreviewTexture != null && characterPreviewTexture.IsCreated()" in mobile_hud,
    "preview materials support both URP and built-in colour properties":
        'material.HasProperty("_BaseColor")' in mobile_hud
        and 'material.HasProperty("_Color")' in mobile_hud,
}
failed_preview3d_checks = [name for name, passed in preview3d_checks.items() if not passed]
if failed_preview3d_checks:
    print("\\n3D CHARACTER PREVIEW VALIDATION FAILED:")
    for name in failed_preview3d_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"3D character preview validation passed: {len(preview3d_checks)} checks.")

# PlayerPrefs snapshots must not be accepted if Android interrupts a multi-key save.
save_transaction_checks = {
    "Continue is unavailable while a save transaction is pending":
        'PlayerPrefs.GetInt("LastDays.SavePending", 0) == 0' in bootstrap
        and 'PlayerPrefs.GetInt("LastDays.SaveVersion", 0) == 2' in bootstrap,
    "save transaction is marked pending and flushed before snapshot fields are overwritten":
        bootstrap.index('PlayerPrefs.SetInt("LastDays.SavePending", 1);') <
        bootstrap.index('PlayerPrefs.SetFloat("LastDays.SaveX", p.x);')
        and bootstrap.index('PlayerPrefs.SetInt("LastDays.SavePending", 1);') <
        bootstrap.index('PlayerPrefs.Save();', bootstrap.index('PlayerPrefs.SetInt("LastDays.SavePending", 1);')),
    "save completion marker is written only after fields and pending marker is cleared":
        bootstrap.index('PlayerPrefs.SetInt("LastDays.SaveVersion", 2);') <
        bootstrap.index('PlayerPrefs.DeleteKey("LastDays.SavePending");', bootstrap.index('PlayerPrefs.SetInt("LastDays.SaveVersion", 2);')),
    "load validation rejects interrupted save transactions":
        'PlayerPrefs.GetInt("LastDays.SavePending", 0) == 0' in bootstrap[
            bootstrap.index("private bool HasValidSavedPlayerState()"):
            bootstrap.index("private void DiscardInvalidSave()")
        ],
    "invalid-save and death cleanup clear the pending marker":
        bootstrap.count('PlayerPrefs.DeleteKey("LastDays.SavePending");') >= 3,
}
failed_save_transaction_checks = [
    name for name, passed in save_transaction_checks.items() if not passed
]
if failed_save_transaction_checks:
    print("\\nSAVE TRANSACTION VALIDATION FAILED:")
    for name in failed_save_transaction_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Save transaction validation passed: {len(save_transaction_checks)} checks.")


# Android may deliver pause and focus callbacks in different orders. Keep the
# infected AI suspended until both lifecycle signals confirm the app is active.
infected_lifecycle_checks = {
    "infected AI tracks pause and focus as independent lifecycle states":
        "private bool applicationPaused;" in zombie
        and "private bool applicationUnfocused;" in zombie
        and "applicationPaused || applicationUnfocused" in zombie,
    "focus callbacks do not overwrite the Android pause state":
        "private void OnApplicationFocus(bool hasFocus)" in zombie
        and "applicationUnfocused = !hasFocus;" in zombie
        and "applicationPaused = !hasFocus;" not in zombie,
    "resume grace frames remain after both lifecycle signals recover":
        "if (!paused) resumeGraceFrames = 2;" in zombie
        and "if (hasFocus) resumeGraceFrames = 2;" in zombie,
}
failed_infected_lifecycle_checks = [
    name for name, passed in infected_lifecycle_checks.items() if not passed
]
if failed_infected_lifecycle_checks:
    print("\\nINFECTED ANDROID LIFECYCLE VALIDATION FAILED:")
    for name in failed_infected_lifecycle_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected Android lifecycle validation passed: {len(infected_lifecycle_checks)} checks.")



# Player movement and survival simulation must stop whenever Android backgrounds
# the app or delivers focus loss without a pause callback.
player_app_lifecycle_checks = {
    "player tracks Android pause and focus as independent states":
        "private bool applicationPaused;" in player
        and "private bool applicationUnfocused;" in player
        and "applicationPaused || applicationUnfocused" in player,
    "player pause callback updates only its own lifecycle signal":
        "applicationPaused = paused;" in player
        and "applicationPaused = !hasFocus;" not in player,
    "player focus callback updates only its own lifecycle signal":
        "applicationUnfocused = !hasFocus;" in player
        and "applicationUnfocused = paused;" not in player,
    "player clears movement and combat inputs on both background transitions":
        "if (paused) ResetTouchState();" in player
        and "if (!hasFocus) ResetTouchState();" in player,
    "player skips movement and camera updates while paused or unfocused":
        player.index("if (applicationPaused || applicationUnfocused) return;")
        < player.index("GameBootstrap bootstrap = GameBootstrap.Instance;"),
    "player waits two frames after either resume signal":
        "else resumeGraceFrames = 2;" in player
        and "if (hasFocus) resumeGraceFrames = 2;" in player
        and "if (resumeGraceFrames > 0)" in player,
}
failed_player_app_lifecycle_checks = [
    name for name, passed in player_app_lifecycle_checks.items() if not passed
]
if failed_player_app_lifecycle_checks:
    print("\\nPLAYER ANDROID LIFECYCLE VALIDATION FAILED:")
    for name in failed_player_app_lifecycle_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Player Android lifecycle validation passed: {len(player_app_lifecycle_checks)} checks.")

bootstrap_app_lifecycle_checks = {
    "bootstrap records Android pause and focus independently":
        "private bool applicationPaused;" in bootstrap
        and "private bool applicationUnfocused;" in bootstrap
        and "applicationPaused = paused;" in bootstrap
        and "applicationUnfocused = !hasFocus;" in bootstrap
        and "!applicationPaused && !applicationUnfocused" in bootstrap,
    "bootstrap preserves a checkpoint when pause or focus is lost":
        "if (paused) SaveGame();" in bootstrap
        and "if (!hasFocus) SaveGame();" in bootstrap,
    "periodic PlayerPrefs writes stop while either lifecycle signal is inactive":
        "if (!applicationPaused && !applicationUnfocused" in bootstrap
        and bootstrap.index("if (!applicationPaused && !applicationUnfocused")
        < bootstrap.index("saveTimer += Time.deltaTime;"),
}
failed_bootstrap_app_lifecycle_checks = [
    name for name, passed in bootstrap_app_lifecycle_checks.items() if not passed
]
if failed_bootstrap_app_lifecycle_checks:
    print("\\nBOOTSTRAP ANDROID LIFECYCLE VALIDATION FAILED:")
    for name in failed_bootstrap_app_lifecycle_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Bootstrap Android lifecycle validation passed: {len(bootstrap_app_lifecycle_checks)} checks.")

survival_app_lifecycle_checks = {
    "survival stats track pause and focus independently":
        "private bool applicationPaused;" in survival
        and "private bool applicationUnfocused;" in survival
        and "applicationPaused || applicationUnfocused" in survival,
    "survival update exits before changing hunger thirst or stamina while backgrounded":
        survival.index("if (applicationPaused || applicationUnfocused) return;")
        < survival.index("Hunger = Mathf.Max(0f, Hunger - 0.045f * delta);"),
    "survival stats wait two frames after returning to the foreground":
        "if (hasFocus) resumeGraceFrames = 2;" in survival
        and "if (!paused) resumeGraceFrames = 2;" in survival
        and "if (resumeGraceFrames > 0)" in survival,
}
failed_survival_app_lifecycle_checks = [
    name for name, passed in survival_app_lifecycle_checks.items() if not passed
]
if failed_survival_app_lifecycle_checks:
    print("\\nSURVIVAL ANDROID LIFECYCLE VALIDATION FAILED:")
    for name in failed_survival_app_lifecycle_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Survival Android lifecycle validation passed: {len(survival_app_lifecycle_checks)} checks.")


# Cached obstacle detours must be refreshed if they point away from a changed goal.
infected_goal_steering_checks = {
    "steering normalizes the current goal direction once":
        "Vector3 normalizedDesired = desiredDirection.normalized;" in zombie,
    "steering detects cached directions that oppose the current goal":
        "bool cachedDirectionIsStale = cachedSteeringDirection.sqrMagnitude > 0.0001f" in zombie
        and "Vector3.Dot(cachedSteeringDirection.normalized, normalizedDesired) < 0.35f" in zombie,
    "stale steering forces a refresh before reusing the cached detour":
        "cachedDirectionIsStale || stuckStateChanged)" in zombie
        and "ApplyCrowdSeparation(normalizedDesired)" in zombie,
}
failed_infected_goal_steering_checks = [
    name for name, passed in infected_goal_steering_checks.items() if not passed
]
if failed_infected_goal_steering_checks:
    print("\\nINFECTED GOAL STEERING VALIDATION FAILED:")
    for name in failed_infected_goal_steering_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected goal steering validation passed: {len(infected_goal_steering_checks)} checks.")


# A stuck-recovery transition must invalidate a cached detour immediately.
infected_stuck_steering_checks = {
    "steering remembers whether its previous refresh happened during stuck recovery":
        "private bool cachedSteeringWasStuck;" in zombie,
    "entering or leaving stuck recovery is detected as a steering-state change":
        "bool currentlyStuck = Time.time < stuckUntil;" in zombie
        and "bool stuckStateChanged = currentlyStuck != cachedSteeringWasStuck;" in zombie,
    "a stuck-state transition forces a fresh obstacle and crowd steering calculation":
        "cachedDirectionIsStale || stuckStateChanged)" in zombie
        and "cachedSteeringWasStuck = currentlyStuck;" in zombie
        and "AvoidObstacles(" in zombie,
}
failed_infected_stuck_steering_checks = [
    name for name, passed in infected_stuck_steering_checks.items() if not passed
]
if failed_infected_stuck_steering_checks:
    print("\\nINFECTED STUCK-STEERING VALIDATION FAILED:")
    for name in failed_infected_stuck_steering_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected stuck-steering validation passed: {len(infected_stuck_steering_checks)} checks.")

# Dense hordes can exceed the initial overlap buffer. Expand the reusable
# collider buffer before computing crowd separation so nearby infected are not
# silently omitted in larger groups.
infected_crowd_buffer_checks = {
    "crowd separation expands a saturated non-allocating overlap buffer":
        "Physics.OverlapSphereNonAlloc(center, radius, nearbyInfected" in zombie
        and "while (count == nearbyInfected.Length && nearbyInfected.Length < 256)" in zombie
        and "System.Array.Resize(ref nearbyInfected, nearbyInfected.Length * 2);" in zombie,
    "crowd actor cache grows to match the overlap result":
        "if (nearbyInfectedActors.Length < count)" in zombie
        and "System.Array.Resize(ref nearbyInfectedActors, count);" in zombie,
}
failed_infected_crowd_buffer_checks = [
    name for name, passed in infected_crowd_buffer_checks.items() if not passed
]
if failed_infected_crowd_buffer_checks:
    print("\\nINFECTED CROWD BUFFER VALIDATION FAILED:")
    for name in failed_infected_crowd_buffer_checks:
        print(f"  - {name}")
    sys.exit(1)
print(f"Infected crowd buffer validation passed: {len(infected_crowd_buffer_checks)} checks.")

