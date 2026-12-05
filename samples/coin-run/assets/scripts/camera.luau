--Constants
-- sits up and behind the player, world is +z forward so behind means negative z
local OFFSET = vector.create(0, 6, -9)
local FOLLOW_RATE = 4

local followCamera = {}

--Functions
-- euler degrees that point local +z from one spot at another, x is pitch down and y is yaw
local function lookRotation(from: vector, to: vector): vector
	local delta: vector = to - from
	local flatDistance: number = math.sqrt(delta.x * delta.x + delta.z * delta.z)
	local pitch: number = math.deg(math.atan2(-delta.y, flatDistance))
	local yaw: number = math.deg(math.atan2(delta.x, delta.z))
	return vector.create(pitch, yaw, 0)
end

function followCamera:start()
	self.target = net.local_entity() or scene.find("Player")
	if self.target == nil then
		log.warn("camera found no Player to follow")
		return
	end

	-- snap on the first frame so the opening shot is already framed
	local targetPosition: vector = transform.get_position(self.target)
	local start: vector = targetPosition + OFFSET
	transform.set_position(self.entity, start)
	transform.set_rotation(self.entity, lookRotation(start, targetPosition))
end

-- reference-pixel hud: counter pinned to the top left, banner centred once every coin is in
local function drawHud()
	local collected: number = state.get("coins") or 0
	local total: number = state.get("coins_total") or 0
	ui.color(1, 1, 1)
	ui.text("Coins " .. collected .. "/" .. total, 16, 12, 28)
	if state.get("won") then
		ui.color(1, 0.85, 0.2)
		ui.text("You win!", 0, -60, 72, "center")
	end
end

function followCamera:update(dt: number)
	-- late joiners get their copy after the camera started, so keep preferring it
	local owned = net.local_entity()
	if owned ~= nil then
		self.target = owned
	end

	if self.target == nil or not scene.exists(self.target) then
		return
	end

	local targetPosition: vector = transform.get_position(self.target)
	local wanted: vector = targetPosition + OFFSET
	local current: vector = transform.get_position(self.entity)
	-- frame-rate independent ease toward the wanted spot
	local blend: number = 1 - math.exp(-FOLLOW_RATE * dt)
	local nextPosition: vector = current + (wanted - current) * blend
	transform.set_position(self.entity, nextPosition)
	transform.set_rotation(self.entity, lookRotation(nextPosition, targetPosition))
	drawHud()
end

return followCamera
