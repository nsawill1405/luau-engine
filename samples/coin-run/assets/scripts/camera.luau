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
	self.target = scene.find("Player")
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

function followCamera:update(dt: number)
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
end

return followCamera
