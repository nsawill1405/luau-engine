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
end

return camera
