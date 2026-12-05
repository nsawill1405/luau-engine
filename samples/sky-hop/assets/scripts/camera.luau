--Constants
local CAMERA_Z = -15
local LEAD_X = 2
local FOLLOW_SPEED = 4
local MIN_Y = 3.5

local camera = {}

--Functions
function camera:start()
	self.target = scene.find("Player")
end

-- reference-pixel hud: counter pinned to the top left, banner centred once the level is done
local function drawHud()
	local collected = state.get("gems") or 0
	local total = state.get("gems_total") or 0
	ui.color(1, 1, 1)
	ui.text("Gems " .. collected .. "/" .. total, 16, 12, 28)
	if state.get("won") then
		ui.color(0.4, 1, 0.6)
		ui.text("Level complete!", 0, -60, 72, "center")
	end
end

function camera:update(dt: number)
	if self.target == nil or not scene.exists(self.target) then
		return
	end

	local playerPosition: vector = transform.get_position(self.target)
	local current: vector = transform.get_position(self.entity)
	local blend: number = math.min(1, FOLLOW_SPEED * dt)
	local wantedY: number = math.max(playerPosition.y, MIN_Y)
	local nextX: number = current.x + (playerPosition.x + LEAD_X - current.x) * blend
	local nextY: number = current.y + (wantedY - current.y) * blend
	transform.set_position(self.entity, vector.create(nextX, nextY, CAMERA_Z))
	drawHud()
end

return camera
