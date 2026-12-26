-- Simpiens Agentic Asset Studio: Headless Aseprite Lua Post-Processor (Epic ART Plan 2, ART-2)
-- Invoked via:
--   aseprite -b --script-param spec=/path/to/spec.json --script tools/studio/studio_postprocess.lua
--
-- Spec JSON schema:
-- {
--   "width": 32,
--   "height": 48,
--   "palette": "/abs/path/to/hearthlight.gpl",
--   "out_ase": "/abs/path/to/out.aseprite",
--   "pivot": [16, 46],
--   "durations_ms": [150, 150, ...],
--   "tags": [ { "name": "walk_se", "from": 0, "to": 3, "direction": "forward" } ],
--   "layers": [
--     {
--       "name": "shadow",
--       "frames": ["/abs/path/f0.png", ...],
--       "quantize": false,
--       "alpha_threshold": null,
--       "strip_orphans": false,
--       "outline_rgb": null,
--       "visible": true
--     }
--   ]
-- }

local specPath = app.params["spec"]
if not specPath or specPath == "" then
  error("Missing required --script-param spec=<path.json>")
end

local f = io.open(specPath, "r")
if not f then
  error("Cannot open spec file: " .. specPath)
end
local rawJson = f:read("*a")
f:close()

local spec = json.decode(rawJson)
if not spec then
  error("Failed to decode JSON spec: " .. specPath)
end

local function loadPaletteRgb(gplPath)
  local list = {}
  local pf = io.open(gplPath, "r")
  if not pf then error("Cannot open palette: " .. gplPath) end
  for line in pf:lines() do
    local r, g, b = line:match("^%s*(%d+)%s+(%d+)%s+(%d+)")
    if r and g and b then
      table.insert(list, { tonumber(r), tonumber(g), tonumber(b) })
    end
  end
  pf:close()
  if #list == 0 then error("Empty palette: " .. gplPath) end
  return list
end

local function nearestColor(r, g, b, palList, allowedIndices)
  local bestDist = 1e18
  local best = palList[1]
  if allowedIndices and #allowedIndices > 0 then
    for _, idx in ipairs(allowedIndices) do
      local c = palList[idx]
      if c then
        local dr = r - c[1]
        local dg = g - c[2]
        local db = b - c[3]
        local rmean = (r + c[1]) * 0.5
        -- Perceptually weighted redmean RGB distance (keeps warm Hearthlight hues accurate)
        local dist = (2 + rmean / 256) * dr * dr + 4 * dg * dg + (2 + (255 - rmean) / 256) * db * db
        if dist < bestDist then
          bestDist = dist
          best = c
        end
      end
    end
  else
    for i = 1, #palList do
      local c = palList[i]
      local dr = r - c[1]
      local dg = g - c[2]
      local db = b - c[3]
      local rmean = (r + c[1]) * 0.5
      local dist = (2 + rmean / 256) * dr * dr + 4 * dg * dg + (2 + (255 - rmean) / 256) * db * db
      if dist < bestDist then
        bestDist = dist
        best = c
      end
    end
  end
  return best[1], best[2], best[3]
end

local function processImage(img, layerSpec, palList)
  local w = img.width
  local h = img.height
  local alphaThreshold = layerSpec.alpha_threshold
  local doQuantize = layerSpec.quantize == true
  local stripOrphans = layerSpec.strip_orphans == true
  local outlineRgb = layerSpec.outline_rgb
  local allowedIndices = layerSpec.palette_indices
  local tintNeutral = layerSpec.neutral_ramp == true

  -- If neutral_ramp is enabled, restrict quantization to the 6 neutral paper-doll tint colors (indices 51..56) + outline (1)
  if tintNeutral and (not allowedIndices or #allowedIndices == 0) then
    allowedIndices = {}
    for idx = math.max(1, #palList - 5), #palList do
      table.insert(allowedIndices, idx)
    end
  end

  local clear = app.pixelColor.rgba(0, 0, 0, 0)

  -- Pass 1: alpha threshold + palette quantization
  for y = 0, h - 1 do
    for x = 0, w - 1 do
      local p = img:getPixel(x, y)
      local r = app.pixelColor.rgbaR(p)
      local g = app.pixelColor.rgbaG(p)
      local b = app.pixelColor.rgbaB(p)
      local a = app.pixelColor.rgbaA(p)
      if alphaThreshold ~= nil then
        if a < alphaThreshold then
          img:drawPixel(x, y, clear)
        else
          if doQuantize then
            r, g, b = nearestColor(r, g, b, palList, allowedIndices)
          end
          img:drawPixel(x, y, app.pixelColor.rgba(r, g, b, 255))
        end
      elseif a == 0 then
        img:drawPixel(x, y, clear)
      elseif doQuantize then
        r, g, b = nearestColor(r, g, b, palList, allowedIndices)
        img:drawPixel(x, y, app.pixelColor.rgba(r, g, b, a))
      end
    end
  end

  -- Pass 2: strip single isolated orphan pixels (0 opaque 8-neighbors)
  if stripOrphans then
    local toClear = {}
    for y = 0, h - 1 do
      for x = 0, w - 1 do
        if app.pixelColor.rgbaA(img:getPixel(x, y)) > 0 then
          local neighbors = 0
          for dy = -1, 1 do
            for dx = -1, 1 do
              if not (dx == 0 and dy == 0) then
                local nx, ny = x + dx, y + dy
                if nx >= 0 and nx < w and ny >= 0 and ny < h then
                  if app.pixelColor.rgbaA(img:getPixel(nx, ny)) > 0 then
                    neighbors = neighbors + 1
                  end
                end
              end
            end
          end
          if neighbors == 0 then
            table.insert(toClear, { x, y })
          end
        end
      end
    end
    for _, pt in ipairs(toClear) do
      img:drawPixel(pt[1], pt[2], clear)
    end
  end

  -- Pass 3: crisp 1px exterior outline (4-connected) in warm umber or specified RGB
  if outlineRgb and #outlineRgb == 3 then
    local outCol = app.pixelColor.rgba(outlineRgb[1], outlineRgb[2], outlineRgb[3], 255)
    local toOutline = {}
    for y = 0, h - 1 do
      for x = 0, w - 1 do
        if app.pixelColor.rgbaA(img:getPixel(x, y)) == 0 then
          local touches = false
          local dirs = { { -1, 0 }, { 1, 0 }, { 0, -1 }, { 0, 1 } }
          for _, d in ipairs(dirs) do
            local nx, ny = x + d[1], y + d[2]
            if nx >= 0 and nx < w and ny >= 0 and ny < h then
              if app.pixelColor.rgbaA(img:getPixel(nx, ny)) > 0 then
                touches = true
                break
              end
            end
          end
          if touches then
            table.insert(toOutline, { x, y })
          end
        end
      end
    end
    for _, pt in ipairs(toOutline) do
      img:drawPixel(pt[1], pt[2], outCol)
    end
  end
end

local palList = loadPaletteRgb(spec.palette)
local palObj = Palette { fromFile = spec.palette }

local width = spec.width
local height = spec.height
local frameCount = #spec.durations_ms
if frameCount < 1 then error("Spec must specify at least 1 frame in durations_ms") end

local spr = Sprite(width, height, ColorMode.RGB)
spr:setPalette(palObj)

-- Create required frames (frame 1 already exists)
for i = 2, frameCount do
  spr:newEmptyFrame()
end
for i = 1, frameCount do
  spr.frames[i].duration = (spec.durations_ms[i] or 150) / 1000.0
end

-- Populate layers in bottom-to-top order
local firstLayer = true
for _, layerSpec in ipairs(spec.layers) do
  local layer
  if firstLayer then
    layer = spr.layers[1]
    firstLayer = false
  else
    layer = spr:newLayer()
  end
  layer.name = layerSpec.name
  layer.isVisible = (layerSpec.visible ~= false)
  if layerSpec.opacity ~= nil then
    layer.opacity = layerSpec.opacity
  end

  local framePaths = layerSpec.frames or {}
  for fIdx = 1, frameCount do
    local pngPath = framePaths[fIdx]
    if pngPath and pngPath ~= "" then
      local loaded = Image { fromFile = pngPath }
      if not loaded then
        error("Failed to load frame PNG: " .. pngPath)
      end
      local canvas = Image(width, height, ColorMode.RGB)
      local ox = math.floor((width - loaded.width) / 2)
      local oy = height - loaded.height
      if layerSpec.center_y == true then
        oy = math.floor((height - loaded.height) / 2)
      end
      canvas:drawImage(loaded, Point(ox, oy))
      processImage(canvas, layerSpec, palList)
      spr:newCel(layer, spr.frames[fIdx], canvas, Point(0, 0))
    end
  end
end

-- Create animation tags (spec indices are 0-based; Aseprite Lua is 1-based)
if spec.tags then
  for _, tagSpec in ipairs(spec.tags) do
    local tag = spr:newTag(tagSpec.from + 1, tagSpec.to + 1)
    tag.name = tagSpec.name
    if tagSpec.direction == "reverse" then
      tag.aniDir = AniDir.REVERSE
    elseif tagSpec.direction == "pingpong" then
      tag.aniDir = AniDir.PING_PONG
    else
      tag.aniDir = AniDir.FORWARD
    end
  end
end

-- Create pivot slice
if spec.pivot and #spec.pivot == 2 then
  local sl = spr:newSlice(Rectangle(0, 0, width, height))
  sl.name = "pivot"
  sl.pivot = Point(spec.pivot[1], spec.pivot[2])
end

spr:saveAs(spec.out_ase)
print("POSTPROCESS_OK:" .. spec.out_ase .. " (" .. width .. "x" .. height .. ", frames=" .. frameCount .. ", layers=" .. #spr.layers .. ", tags=" .. #spr.tags .. ")")
