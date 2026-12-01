local owner = CreateFrame("Frame")
local prefixes = { "CTRL-SHIFT-", "ALT-CTRL-SHIFT-", "ALT-CTRL-", "ALT-SHIFT-" }
local shortcuts = {}
local barShortcuts = {}
local barFallbackShortcuts = {}
for _, prefix in ipairs(prefixes) do
    for key = 1, 12 do
        if key ~= 4 then shortcuts[#shortcuts + 1] = prefix .. "F" .. key end
    end
    for key = string.byte("A"), string.byte("Z") do
        shortcuts[#shortcuts + 1] = prefix .. string.char(key)
    end
end
for _, prefix in ipairs(prefixes) do
    for _, key in ipairs({ "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" }) do
        barShortcuts[#barShortcuts + 1] = prefix .. key
    end
end
for _, prefix in ipairs({ "CTRL-", "SHIFT-" }) do
    for key = 1, 12 do
        barShortcuts[#barShortcuts + 1] = prefix .. (prefix == "CTRL-" and key == 4 and "/" or "F" .. key)
    end
    for key = string.byte("A"), string.byte("Z") do
        barFallbackShortcuts[#barFallbackShortcuts + 1] = prefix .. string.char(key)
    end
end
for key = string.byte("A"), string.byte("Z") do
    shortcuts[#shortcuts + 1] = "ALT-" .. string.char(key)
end

local poisonIDs = {
    [3775]=true, [3776]=true, [5237]=true, [6947]=true, [6949]=true, [6950]=true,
    [8926]=true, [8927]=true, [8928]=true, [2892]=true, [2893]=true, [8984]=true,
    [8985]=true, [20844]=true, [10918]=true, [10920]=true, [10921]=true, [10922]=true,
}
local buttons = {}
local formData = PhoneBoxFormData
local campTentID = 279978
-- Profession opener spells in the Classic spellbook. Rank upgrades share the base spell.
local professionSpells = {
    [2259]=true, [2018]=true, [7411]=true, [4036]=true, [3273]=true, [2550]=true,
    [2108]=true, [3908]=true, [2575]=true, [2366]=true, [8613]=true, [7620]=true,
}
local craftingSkills = { 129, 164, 165, 171, 185, 197, 202, 333 }
local professionButtons = {}

local function collectCompanions(add)
    local journal = C_PetJournal
    if not journal or not journal.GetOwnedPetIDs or not journal.GetPetInfoTableByPetID then return end
    local companions = {}
    for _, id in ipairs(journal.GetOwnedPetIDs() or {}) do
        if type(id) == "string" and id:match("^BattlePet%-%x+%-%x+$") then
            local pet = journal.GetPetInfoTableByPetID(id)
            local name = pet and (pet.customName or pet.name)
            if name and name ~= "" then
                companions[#companions + 1] = { id = id, name = name, icon = pet.icon, favorite = pet.isFavorite == true }
            end
        end
    end
    table.sort(companions, function(a, b)
        if a.favorite ~= b.favorite then return a.favorite end
        if a.name ~= b.name then return a.name < b.name end
        return a.id < b.id
    end)
    local summon = SLASH_SUMMON_BATTLE_PET1 or "/summonpet"
    for _, pet in ipairs(companions) do
        add("pet", "COMPANION:" .. pet.id, pet.name, pet.icon,
            { type = "macro", macrotext = summon .. " " .. pet.id })
    end
end

local function collectActions(class)
    local actions, seen = {}, {}
    local function add(kind, id, name, icon, attr, forms, opens, binding)
        if not name or name == "" or seen[id] then return end
        seen[id] = true
        actions[#actions + 1] = { kind = kind, id = id, name = name, icon = tonumber(icon) or 0,
            attr = attr, forms = forms or "", opens = opens or 0, binding = binding }
    end
    local trade = C_TradeSkillUI
    if trade and trade.GetProfessionInfoBySkillLineID and trade.OpenTradeSkill then
        for _, skill in ipairs(craftingSkills) do
            local ok, info = pcall(trade.GetProfessionInfoBySkillLineID, skill)
            if ok and info and info.professionName and (info.skillLevel or 0) > 0 then
                local frameName = "PhoneBoxProfession" .. skill
                if not professionButtons[skill] then
                    local skillID = skill
                    local button = CreateFrame("Button", frameName, owner)
                    button:RegisterForClicks("LeftButtonUp")
                    button:SetScript("OnClick", function()
                        if not InCombatLockdown() then trade.OpenTradeSkill(skillID) end
                    end)
                    professionButtons[skill] = button
                end
                local icon = trade.GetTradeSkillTexture and trade.GetTradeSkillTexture(skill)
                add("profession", class .. ":" .. info.professionName, info.professionName, icon,
                    nil, nil, nil, "CLICK " .. frameName .. ":LeftButton")
            end
        end
    end
    local bank = Enum.SpellBookSpellBank.Player
    for line = 1, C_SpellBook.GetNumSpellBookSkillLines() do
        local info = C_SpellBook.GetSpellBookSkillLineInfo(line)
        if info and not info.offSpecID and not info.shouldHide then
            for slot = info.itemIndexOffset + 1, info.itemIndexOffset + info.numSpellBookItems do
                local spell = C_SpellBook.GetSpellBookItemInfo(slot, bank)
                if spell and spell.itemType == Enum.SpellBookItemType.Spell and not spell.isPassive
                    and not spell.isOffSpec and not C_SpellBook.IsSpellBookItemLowRank(slot, bank)
                    and spell.name and spell.name ~= "" then
                    local id = spell.spellID or spell.actionID
                    local base = id and C_SpellBook.FindBaseSpellByID(id)
                    local kind = (professionSpells[id] or professionSpells[base]) and "profession" or "spell"
                    add(kind, class .. ":" .. spell.name, spell.name, spell.iconID, nil,
                        formData.requires[id] or formData.requires[base], formData.opens[id] or formData.opens[base])
                end
            end
        end
    end
    if #actions == 0 then return actions end

    local function addPartyAction(id, name, command)
        add("macro", "PARTY:" .. id, name, nil, nil, nil, nil, command)
    end
    addPartyAction("NEXT_ENEMY", "Next Enemy", "TARGETNEARESTENEMY")
    addPartyAction("READY_CHECK", "Ready Check", "PHONEBOX_READYCHECK")
    addPartyAction("GROUP_FINDER", "Group Finder", "PHONEBOX_GROUPFINDER")
    addPartyAction("MARK_SKULL", "Skull Marker", "RAIDTARGET8")
    addPartyAction("MARK_CROSS", "Cross Marker", "RAIDTARGET7")
    addPartyAction("CLEAR_MARKER", "Clear Marker", "RAIDTARGETNONE")

    local openers = {}
    for _, action in ipairs(actions) do
        if action.opens > 0 then openers[action.opens] = action end
    end
    local function exit(label, id, formIDs, opener, command, destination)
        add("macro", "EXIT:" .. class .. ":" .. id, label, opener.icon,
            { type = "macro", macrotext = command }, formIDs, destination)
    end
    local function cancelAura(form, label, condition, destination)
        local opener = openers[form]
        if opener then
            exit(label, form, tostring(form), opener, "/cancelaura " .. condition .. opener.name, destination)
        end
    end
    if class == "ROGUE" then
        cancelAura(30, "Leave Stealth", "[stealth] ")
    elseif class == "DRUID" then
        cancelAura(30, "Leave Prowl", "[stealth] ", 1)
        local forms, icon = {}, nil
        for _, form in ipairs({ 1, 2, 3, 4, 5, 31 }) do
            if openers[form] then
                forms[#forms + 1] = form
                icon = icon or openers[form]
            end
        end
        if icon then exit("Return to caster form", "caster", table.concat(forms, ","), icon, "/cancelform [form]") end
    elseif class == "WARRIOR" and openers[17] then
        local forms = {}
        for _, form in ipairs({ 18, 19, 24 }) do
            if openers[form] then forms[#forms + 1] = form end
        end
        if #forms > 0 then
            exit("Return to Battle Stance", "battle", table.concat(forms, ","), openers[17], "/cast " .. openers[17].name, 17)
        end
    elseif class == "PRIEST" then
        cancelAura(28, "Leave Shadowform", "")
    elseif class == "SHAMAN" then
        cancelAura(16, "Leave Ghost Wolf", "")
    elseif class == "WARLOCK" then
        cancelAura(22, "Leave Metamorphosis", "")
    end

    for slot = 13, 14 do
        local id = GetInventoryItemID("player", slot)
        if id and C_Item.GetItemSpell(id) then
            add("item", "TRINKET:" .. slot, "Use trinket " .. (slot - 12),
                GetInventoryItemTexture("player", slot), { type = "macro", macrotext = "/use " .. slot })
        end
    end

    local function itemClass(id)
        return select(6, C_Item.GetItemInfoInstant(id))
    end
    local function isFishingRod(id)
        if not id then return false end
        local classID, subClass = itemClass(id)
        return classID == 2 and subClass == 20
    end
    local equipped = GetInventoryItemID("player", 16)
    local rod = isFishingRod(equipped) and equipped or nil
    local hearthstone
    for bag = 0, NUM_BAG_SLOTS do
        for slot = 1, C_Container.GetContainerNumSlots(bag) do
            local id = C_Container.GetContainerItemID(bag, slot)
            if id then
                local name = C_Item.GetItemNameByID(id)
                local icon = C_Item.GetItemIconByID(id)
                local use, useSpell = C_Item.GetItemSpell(id)
                if id == 6948 or not hearthstone and useSpell == 8690 then hearthstone = id end
                if not rod and isFishingRod(id) then rod = id end
                local poison = class == "ROGUE" and (poisonIDs[id] or
                    (GetLocale() == "enUS" and name and name:lower():match(" poison[%sivx]*$")))
                if poison and name then
                    add("poison", "POISON:" .. id .. ":16", name .. " (Main hand)", icon,
                        { type = "item", item = "item:" .. id, ["target-slot"] = 16 })
                    add("poison", "POISON:" .. id .. ":17", name .. " (Off hand)", icon,
                        { type = "item", item = "item:" .. id, ["target-slot"] = 17 })
                elseif id == campTentID then
                    add("item", "ITEM:" .. id, name or "Camp Tent", icon, { type = "item", item = "item:" .. id })
                elseif name and use and not C_Item.IsEquippableItem(id) then
                    local classID, subClass = itemClass(id)
                    local kind = "item"
                    if classID == 0 and subClass == 5 then kind = "food" end
                    if classID == 0 and subClass == 1 then kind = "potion" end
                    add(kind, "ITEM:" .. id, name, icon, { type = "item", item = "item:" .. id })
                end
            end
        end
    end
    if hearthstone then
        add("item", "ADVENTURE:HEARTHSTONE", "Hearthstone", C_Item.GetItemIconByID(hearthstone),
            { type = "item", item = "item:" .. hearthstone })
    end
    if rod then
        local name
        for _, id in ipairs({1240983, 1240970, 1240959, 1240948, 18248, 7732, 7731, 7620, 131474}) do
            if C_SpellBook.IsSpellKnown(id, bank) then name = C_Spell.GetSpellName(id); break end
        end
        local category = C_Item.GetItemSubClassInfo(2, 20)
        if name and category then
            local text = "/cast [equipped:" .. category .. "] " .. name
                .. "\n/equip [noequipped:" .. category .. "] item:" .. rod
            add("macro", "ADVENTURE:FISHING", "Fishing", C_Item.GetItemIconByID(rod),
                { type = "macro", macrotext = text })
        end
    end

    if class == "HUNTER" and UnitExists("pet") then
        local commands = {
            PET_ACTION_ATTACK = { "attack", "Pet attack" },
            PET_ACTION_FOLLOW = { "follow", "Pet follow" },
            PET_ACTION_WAIT = { "stay", "Pet stay" },
            PET_MODE_PASSIVE = { "passive", "Pet passive" },
        }
        for slot = 1, (NUM_PET_ACTION_SLOTS or 10) do
            local name, icon, token = GetPetActionInfo(slot)
            local command = token and commands[name]
            if command then
                local texture = type(icon) == "string" and _G[icon] or icon
                if type(texture) == "string" and GetFileIDFromPath then texture = GetFileIDFromPath(texture) end
                add("pet", "PET:" .. command[1], command[2], texture,
                    { type = "macro", macrotext = "/pet" .. command[1] })
            end
        end
    end

    local general, personal = GetNumMacros()
    local character = UnitName("player")
    local realm = GetRealmName()
    local function macro(index, scope)
        local name, icon = GetMacroInfo(index)
        if name then add("macro", "MACRO:" .. scope .. ":" .. name, name, icon, { type = "macro", macro = index }) end
    end
    for index = 1, general do macro(index, "account") end
    for index = 1, personal do macro((MAX_ACCOUNT_MACROS or 120) + index, realm .. ":" .. character) end
    collectCompanions(add)
    return actions
end

local function bindAction(action, index, shortcut)
    if action.binding then
        SetOverrideBinding(owner, false, shortcut, action.binding)
        return GetBindingAction(shortcut, true) == action.binding
    end
    if not action.attr then
        SetOverrideBindingSpell(owner, false, shortcut, action.name)
        return GetBindingAction(shortcut, true) == "SPELL " .. action.name
    end
    local name = "PhoneBoxAction" .. index
    local button = buttons[index]
    if not button then
        button = CreateFrame("Button", name, owner, "SecureActionButtonTemplate")
        button:SetID(0)
        button:RegisterForClicks("AnyDown", "AnyUp")
        buttons[index] = button
    end
    for attribute, value in pairs(action.attr) do button:SetAttribute(attribute, value) end
    SetOverrideBindingClick(owner, false, shortcut, name, "LeftButton")
    return GetBindingAction(shortcut, true) == "CLICK " .. name .. ":LeftButton"
end

local function reserveBarKeys()
    if type(PhoneBoxSpellbookBarKeys) ~= "table" or PhoneBoxSpellbookBarKeys.version ~= 2 then
        PhoneBoxSpellbookBarKeys = { version = 2 }
    end
    local keys = PhoneBoxSpellbookBarKeys
    local taken = {}
    for slot = 1, #barShortcuts do
        local key = keys[slot]
        if type(key) == "number" and barFallbackShortcuts[key] and not taken[key] then
            taken[key] = true
        else
            keys[slot] = nil
        end
    end
    return keys, taken
end

local function bindBarSlot(slot, keys, taken)
    local button = { attr = { type = "action", action = slot } }
    local index = #shortcuts + slot
    local function bind(key)
        return (GetBindingAction(key, true) or "") == "" and bindAction(button, index, key)
    end
    local saved = keys[slot]
    if saved then
        -- Do not repurpose this key for another slot if the action or binding changes.
        if bind(barFallbackShortcuts[saved]) then return true, saved end
        return false, 0
    end
    if bind(barShortcuts[slot]) then return true, 0 end
    for candidate, alternate in ipairs(barFallbackShortcuts) do
        if not taken[candidate] and bind(alternate) then
            taken[candidate] = true
            keys[slot] = candidate
            return true, candidate
        end
    end
    return false, 0
end

local function safe(value)
    -- gsub also returns the count of replacements. Export fields must return one value.
    return (tostring(value):gsub("[%c]", " "))
end

local function actionName(slot, kind, id, actionText)
    local name
    if kind == "spell" and id then
        name = C_Spell and C_Spell.GetSpellName and C_Spell.GetSpellName(id)
        if not name and GetSpellInfo then name = GetSpellInfo(id) end
    elseif kind == "item" and id then
        name = C_Item and C_Item.GetItemNameByID and C_Item.GetItemNameByID(id)
        if not name and GetItemInfo then name = GetItemInfo(id) end
    elseif kind == "macro" and id and GetMacroInfo then
        name = GetMacroInfo(id)
    elseif kind == "flyout" and id and GetFlyoutInfo then
        name = GetFlyoutInfo(id)
    elseif kind == "equipmentset" and id and C_EquipmentSet and C_EquipmentSet.GetEquipmentSetInfo then
        name = C_EquipmentSet.GetEquipmentSetInfo(id)
    end
    if type(name) == "string" and name ~= "" then return name end
    local label = actionText and actionText(slot)
    return type(label) == "string" and label or ""
end

local function update()
    if InCombatLockdown() or not C_SpellBook then return false end
    local className, class = UnitClass("player")
    local character = UnitName("player")
    if not class or not character then return false end
    local actions = collectActions(class)
    if #actions == 0 then return false end

    -- Slots remain reserved even when a different character logs in or a spell is unlearned.
    PhoneBoxSpellbookSlots = PhoneBoxSpellbookSlots or {}
    local slots = PhoneBoxSpellbookSlots
    local taken = {}
    for _, index in pairs(slots) do taken[index] = true end
    local barKeys, barTaken = reserveBarKeys()
    ClearOverrideBindings(owner)
    local output = { class, className, character }
    local level = UnitLevel and UnitLevel("player")
    if type(level) == "number" and level >= 1 and level <= 255 then
        output[#output + 1] = "level\t" .. level
    end
    local unavailable = 0
    for _, action in ipairs(actions) do
        local identity = action.id
        local index = slots[identity]
        if not index then
            for candidate, shortcut in ipairs(shortcuts) do
                if not taken[candidate] and (GetBindingAction(shortcut, true) or "") == "" then
                    index = candidate
                    slots[identity] = index
                    taken[index] = true
                    break
                end
            end
        end
        local shortcut = index and shortcuts[index]
        if shortcut and (GetBindingAction(shortcut, true) or "") == "" and bindAction(action, index, shortcut) then
            output[#output + 1] = table.concat({ index, action.kind, safe(identity), action.icon,
                safe(action.name), action.forms, action.opens }, "\t")
        else
            unavailable = unavailable + 1
        end
    end
    for id, name in pairs(formData.names) do
        output[#output + 1] = table.concat({ "form", id, name }, "\t")
    end
    local actionTexture = C_ActionBar and C_ActionBar.GetActionTexture or GetActionTexture
    if actionTexture and C_ActionBar and C_ActionBar.GetActionBarPage then
        local actionInfo = GetActionInfo or C_ActionBar.GetActionInfo
        local actionText = C_ActionBar.GetActionText or GetActionText
        local hasAction = C_ActionBar.HasAction or HasAction
        local page = C_ActionBar.GetActionBarPage()
        local count = math.min(6, NUM_ACTIONBAR_PAGES or 6)
        output[#output + 1] = table.concat({ "bars", count, math.max(1, math.min(page, count)) }, "\t")
        for slot = 1, count * 12 do
            local icon = actionTexture(slot)
            local kind, id
            if actionInfo then kind, id = actionInfo(slot) end
            local filled = hasAction and hasAction(slot) or (not hasAction and (kind or (type(icon) == "number" and icon > 0)))
            if filled then
                local available, fallback = bindBarSlot(slot, barKeys, barTaken)
                output[#output + 1] = table.concat({ "barSlot", slot, tonumber(icon) or 0,
                    available and 1 or 0, safe(actionName(slot, kind, id, actionText)), fallback }, "\t")
            end
        end
        local offset = GetBonusBarOffset and GetBonusBarOffset() or 0
        page = page == 1 and offset > 0 and ((NUM_ACTIONBAR_PAGES or 6) + offset) or page
        for _, key in ipairs({ "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" }) do
            local binding = GetBindingAction(key, true)
            local slot = binding and tonumber(binding:match("^ACTIONBUTTON(%d+)$"))
            local icon = slot and actionTexture((page - 1) * 12 + slot)
            if type(icon) == "number" then
                output[#output + 1] = table.concat({ "bar", key, icon }, "\t")
            end
        end
    end
    output[#output + 1] = tostring(unavailable)
    PhoneBoxSpellbookExport = "PB8:" .. string.gsub(table.concat(output, "\n"), ".", function(byte)
        return string.format("%02X", string.byte(byte))
    end)
    return true
end

local queued = false
local function refresh()
    if queued then return end
    queued = true
    C_Timer.After(0, function()
        queued = false
        update()
    end)
end

for _, event in ipairs({ "PLAYER_LOGIN", "PLAYER_ENTERING_WORLD", "SPELLS_CHANGED", "PLAYER_REGEN_ENABLED", "UPDATE_MACROS", "BAG_UPDATE_DELAYED",
    "PLAYER_EQUIPMENT_CHANGED", "PET_JOURNAL_LIST_UPDATE", "PLAYER_TALENT_UPDATE", "UPDATE_SHAPESHIFT_FORMS",
    "ACTIONBAR_SLOT_CHANGED", "ACTIONBAR_PAGE_CHANGED", "PLAYER_LEVEL_UP" }) do
    owner:RegisterEvent(event)
end
owner:RegisterUnitEvent("UNIT_PET", "player")
owner:RegisterEvent("PLAYER_LOGOUT")
owner:SetScript("OnEvent", function(_, event)
    if event == "PLAYER_LOGOUT" then
        -- ReloadUI also fires PLAYER_LOGOUT. Save before WoW writes SavedVariables.
        -- In combat, update preserves the last export from outside combat.
        update()
    else
        refresh()
    end
end)

SLASH_PHONEBOXSPELLBOOK1 = "/pbspells"
SlashCmdList.PHONEBOXSPELLBOOK = function()
    if update() then
        ReloadUI()
    else
        print("PhoneBox: Action sync needs a loaded character outside combat.")
    end
end

SLASH_PHONEBOXSPELLBOOKVERSION1 = "/pbversion"
SlashCmdList.PHONEBOXSPELLBOOKVERSION = function()
    local metadata = (C_AddOns and C_AddOns.GetAddOnMetadata) or GetAddOnMetadata
    local version = metadata and metadata("PhoneBoxSpellbook", "Version") or "unknown"
    print("PhoneBox Spellbook " .. version .. ". Check CurseForge for the WoW add-on or open SpellBox Settings on your PC to check for companion updates.")
end

-- The Windows companion samples this visible indicator. WoW controls stealth through
-- its secure state driver. The last swatch represents the public shapeshift form ID.
do
    local indicator = CreateFrame("Frame", "SpellBoxFormIndicator", UIParent)
    indicator:SetFrameStrata("TOOLTIP")
    local first = indicator:CreateTexture(nil, "ARTWORK")
    local second = indicator:CreateTexture(nil, "ARTWORK")
    local idle = indicator:CreateTexture(nil, "ARTWORK")
    local formLow = indicator:CreateTexture(nil, "ARTWORK")
    local formHigh = indicator:CreateTexture(nil, "ARTWORK")
    first:SetColorTexture(250 / 255, 230 / 255, 24 / 255, 1)
    second:SetColorTexture(0.78, 0.10, 0.89, 1)
    idle:SetColorTexture(0.98, 0.45, 0.10, 1)
    local active = CreateFrame("Frame", nil, indicator)
    active:SetFrameLevel(indicator:GetFrameLevel() + 1)
    active:Hide()
    local green = active:CreateTexture(nil, "ARTWORK")
    green:SetAllPoints(active)
    green:SetColorTexture(0.15, 0.94, 0.24, 1)

    local auraForms = {}
    local _, playerClass = UnitClass("player")
    local auraForm = ({ SHAMAN = 16, WARLOCK = 22, PRIEST = 28 })[playerClass]
    if auraForm and C_UnitAuras and C_UnitAuras.GetPlayerAuraBySpellID then
        for spell, id in pairs(formData.opens) do
            if id == auraForm or playerClass == "PRIEST" and id == 32 then
                auraForms[#auraForms + 1] = { spell, id }
            end
        end
    end

    local function showForm()
        local function unknown()
            formLow:SetColorTexture(1, 1, 1, 1)
            formHigh:SetColorTexture(1, 1, 1, 1)
        end
        local id = GetShapeshiftFormID and GetShapeshiftFormID()
        if issecretvalue and issecretvalue(id) then
            unknown()
            return
        end
        id = id or 0
        if id == 0 then
            for _, entry in ipairs(auraForms) do
                local aura = C_UnitAuras.GetPlayerAuraBySpellID(entry[1])
                if (not issecretvalue or not issecretvalue(aura)) and aura then
                    id = entry[2]
                    break
                end
            end
        end
        if id < 0 or id >= 63 then
            unknown()
            return
        end
        -- Use two swatches with only dark or bright channels. Intermediate levels
        -- can shift or clip when an HDR filter changes the displayed colors.
        local function write(swatch, value)
            swatch:SetColorTexture(value % 2, math.floor(value / 2) % 2, math.floor(value / 4), 1)
        end
        write(formLow, id % 8)
        write(formHigh, math.floor(id / 8))
    end

    local function layout()
        local _, screenHeight = GetPhysicalScreenSize()
        local height = UIParent:GetHeight()
        if not screenHeight or screenHeight <= 0 or height <= 0 then return end
        local size = 10 * height / screenHeight
        indicator:ClearAllPoints()
        -- Leave room for performance overlays that occupy the top edge of the game.
        indicator:SetPoint("TOPLEFT", UIParent, "TOPLEFT", size / 2, -size * 4)
        indicator:SetSize(size * 5, size)
        for i, texture in ipairs({ first, second, idle, formLow, formHigh }) do
            texture:ClearAllPoints()
            texture:SetPoint("TOPLEFT", indicator, "TOPLEFT", size * (i - 1), 0)
            texture:SetSize(size, size)
        end
        active:ClearAllPoints()
        active:SetPoint("TOPLEFT", indicator, "TOPLEFT", size * 2, 0)
        active:SetSize(size, size)
    end
    -- Give the indicator its geometry before attaching the optional secure driver.
    -- A failed driver must not stop the ordinary form indicator from initializing.
    local driver
    local function configure()
        if InCombatLockdown() then return end
        layout()
        if driver ~= nil then return end
        if RegisterAttributeDriver then
            driver = pcall(RegisterAttributeDriver, active, "state-visibility", "[stealth] show; hide")
        elseif RegisterStateDriver then
            driver = pcall(RegisterStateDriver, active, "visibility", "[stealth] show; hide")
        else
            driver = false
        end
    end
    configure()
    indicator:RegisterEvent("PLAYER_ENTERING_WORLD")
    indicator:RegisterEvent("DISPLAY_SIZE_CHANGED")
    indicator:RegisterEvent("UI_SCALE_CHANGED")
    indicator:RegisterEvent("PLAYER_REGEN_ENABLED")
    indicator:RegisterEvent("UPDATE_SHAPESHIFT_FORM")
    if #auraForms > 0 then indicator:RegisterUnitEvent("UNIT_AURA", "player") end
    indicator:SetScript("OnEvent", function(_, event)
        if event ~= "UNIT_AURA" and event ~= "UPDATE_SHAPESHIFT_FORM" then configure() end
        showForm()
    end)
    local elapsed = 0
    indicator:SetScript("OnUpdate", function(_, delta)
        if driver or not IsStealthed then return end
        elapsed = elapsed + delta
        if elapsed < 0.2 then return end
        elapsed = 0
        local stealth = IsStealthed()
        if not issecretvalue or not issecretvalue(stealth) then active:SetShown(stealth == true) end
    end)
end
