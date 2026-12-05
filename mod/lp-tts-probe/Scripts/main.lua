-- lp-tts-probe: read-only runtime probe.
--
-- Hooks the voice-related UFunctions that the game might use and logs which
-- ones fire, plus the local Mec_C voice state. It never changes any game
-- state. Log: %LOCALAPPDATA%\lp-tts\probe.log

local localApp = os.getenv("LOCALAPPDATA")
if not localApp or #localApp == 0 then
    localApp = (os.getenv("USERPROFILE") or "") .. "\\AppData\\Local"
end

local root = localApp .. "\\lp-tts"
local logPath = root .. "\\probe.log"

pcall(function()
    os.execute('if not exist "' .. root .. '" mkdir "' .. root .. '"')
end)

local function log(fmt, ...)
    local message
    if select("#", ...) > 0 then
        local ok, formatted = pcall(string.format, fmt, ...)
        message = ok and formatted or tostring(fmt)
    else
        message = tostring(fmt)
    end

    local line = string.format("[%s] %s", os.date("%H:%M:%S"), message)
    print("[lp-tts-probe] " .. line)

    local file = io.open(logPath, "a")
    if file then
        file:write(line .. "\n")
        file:close()
    end
end

local counts = {}

local function bump(name)
    counts[name] = (counts[name] or 0) + 1
    local n = counts[name]
    if n == 1 or n % 200 == 0 then
        log("%s calls=%d", name, n)
    end
end

local function hook(path, name)
    local ok, err = pcall(RegisterHook, path, function()
        bump(name)
    end)

    if ok then
        log("hook installed: %s", path)
    else
        log("hook failed: %s (%s)", path, tostring(err))
    end
end

log("==== probe start ====")
log("UE4SS: %s", tostring(UE4SSVersion or "unknown"))

-- Steam voice path (SteamCorePro plugin).
hook("/Script/SteamCorePro.SteamProUser:GetVoice", "SteamProUser.GetVoice")
hook("/Script/SteamCorePro.SteamProUser:GetAvailableVoice", "SteamProUser.GetAvailableVoice")
hook("/Script/SteamCorePro.SteamProUser:DecompressVoice", "SteamProUser.DecompressVoice")
hook("/Script/SteamCorePro.SteamProUser:StartVoiceRecording", "SteamProUser.StartVoiceRecording")
hook("/Script/SteamCorePro.SteamProUser:StopVoiceRecording", "SteamProUser.StopVoiceRecording")

-- Unreal engine VOIP path.
hook("/Script/Engine.VOIPTalker:BPOnTalkingBegin", "VOIPTalker.BPOnTalkingBegin")
hook("/Script/Engine.VOIPTalker:BPOnTalkingEnd", "VOIPTalker.BPOnTalkingEnd")
hook("/Script/Engine.VOIPTalker:GetVoiceLevel", "VOIPTalker.GetVoiceLevel")

local lastMecCount = -1
local tick = 0

LoopAsync(1000, function()
    tick = tick + 1

    local mecs = FindAllOf("Mec_C") or {}
    if #mecs ~= lastMecCount then
        lastMecCount = #mecs
        log("Mec_C instances=%d", lastMecCount)
    end

    if tick % 5 ~= 0 then
        return
    end

    for index, mec in ipairs(mecs) do
        if mec and mec:IsValid() then
            local parts = {}
            local function add(key, fn)
                local ok, value = pcall(fn)
                parts[#parts + 1] = key .. "=" .. (ok and tostring(value) or "ERR")
            end

            add("canTalk", function() return mec.Can_Talk end)
            add("canHear", function() return mec.Can_Hear end)
            add("voiceSteps", function() return mec.Voice_Steps end)
            add("micExists", function() return mec.Mic_Capture ~= nil end)
            add("micPlaying", function()
                local mic = mec.Mic_Capture
                if mic and mic:IsValid() then
                    return mic:IsPlaying()
                end
                return false
            end)
            add("voipVoiceLevel", function()
                local voip = mec.VOIP
                if voip and voip:IsValid() then
                    return string.format("%.3f", voip:GetVoiceLevel())
                end
                return "nil"
            end)
            add("playerVoice", function()
                local voice = mec.PlayerVoice
                if voice and voice:IsValid() then
                    return voice:GetFullName()
                end
                return "nil"
            end)

            log("mec[%d] %s", index, table.concat(parts, " "))
        end
    end
end)

print("[lp-tts-probe] active. Log: " .. logPath)
