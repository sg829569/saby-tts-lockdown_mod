-- lp-tts: game-side bridge for the LpTTs desktop app.
--
-- This mod deliberately renders nothing. It only drops command files into
-- %LOCALAPPDATA%\lp-tts\commands and reads %LOCALAPPDATA%\lp-tts\status.txt.
-- Keeping the game process free of any D3D11/ImGui hook means lp-tts can be
-- loaded next to DexPatch, jrGUI or any other overlay mod without fighting
-- over the Present swap chain.
--
-- Bindings:
--   F8                 show/hide the always-on-top TTS panel (owned by the app)
--   lptts <text>       queue text
--   lptts stop         stop the current utterance
--   lptts ui           same as F8
--   lptts status       print the app's current status to the console

local localApp = os.getenv("LOCALAPPDATA")
if not localApp or #localApp == 0 then
    local profile = os.getenv("USERPROFILE") or ""
    localApp = profile .. "\\AppData\\Local"
end

local root = localApp .. "\\lp-tts"
local commands = root .. "\\commands"
local statusPath = root .. "\\status.txt"

-- The app creates this on first run; create it here as well so the mod works
-- if the user opens the game before the app.
pcall(function()
    os.execute('if not exist "' .. commands .. '" mkdir "' .. commands .. '"')
end)

local seq = 0
local lastToggle = 0

local function writeFile(path, text)
    local file, err = io.open(path, "wb")
    if not file then
        return false, tostring(err)
    end

    local wrote, writeErr = file:write(text)
    file:close()

    if not wrote then
        return false, tostring(writeErr)
    end

    return true
end

local function speak(text)
    if type(text) ~= "string" then
        return false, "no text"
    end

    text = text:gsub("^\r?\n+", ""):gsub("\r?\n+$", "")
    if #text == 0 then
        return false, "empty text"
    end

    if #text > 4000 then
        text = text:sub(1, 4000)
    end

    seq = (seq + 1) % 10000
    local name = string.format("say_%010d_%04d.txt", os.time(), seq)
    return writeFile(commands .. "\\" .. name, text)
end

local function stop()
    return writeFile(commands .. "\\stop.txt", "1")
end

local function readStatus()
    local file = io.open(statusPath, "rb")
    if not file then
        return nil
    end

    local data = file:read("*a")
    file:close()

    local result = {}
    for key, value in data:gmatch("([%w_]+)=([^\r\n]*)") do
        result[key] = value
    end

    -- The app stamps every write. A stale file means the app exited and its
    -- last status ("speaking") would otherwise stick forever.
    local updated = tonumber(result.updated) or 0
    if os.time() - updated > 15 then
        return nil
    end

    return result
end

local function describeStatus()
    local st = readStatus()
    if not st then
        return "LpTTs app is not running."
    end

    local state
    if st.error and st.error ~= "" then
        state = "error: " .. st.error
    elseif st.speaking == "1" then
        state = "speaking"
    elseif st.queued and st.queued ~= "0" then
        state = "queued: " .. st.queued
    else
        state = "idle"
    end

    local route = (st.out and st.out ~= "") and st.out or "unknown"
    local line = string.format("%s | out: %s", state, route)
    if st.voice and st.voice ~= "" then
        line = line .. " | voice: " .. st.voice
    end
    if st.last and st.last ~= "" then
        line = line .. " | last: " .. st.last
    end
    return line
end

-- Ask the desktop app to show or hide its overlay panel. The debounce keeps a
-- held-down key from spamming the command folder.
local function toggleOverlay()
    local now = os.clock()
    if now - lastToggle < 0.25 then
        return
    end
    lastToggle = now

    local okWrite, err = writeFile(commands .. "\\toggle.txt", "1")
    if not okWrite then
        print("[lp-tts] could not toggle overlay: " .. tostring(err))
    end
end

RegisterKeyBind(0x77, toggleOverlay) -- F8

RegisterConsoleCommandHandler("lptts", function(_, args)
    local first = args and args[1] or nil

    if not first or first == "ui" then
        toggleOverlay()
        return true
    end

    if first == "stop" then
        stop()
        print("[lp-tts] stop queued")
        return true
    end

    if first == "status" then
        print("[lp-tts] " .. describeStatus())
        return true
    end

    local text = table.concat(args, " ")
    local okWrite, err = speak(text)
    if okWrite then
        print("[lp-tts] queued: " .. text)
    else
        print("[lp-tts] failed: " .. tostring(err))
    end
    return true
end)

print("[lp-tts] loaded. F8 toggles the app's overlay panel; console 'lptts <text>' also works.")
