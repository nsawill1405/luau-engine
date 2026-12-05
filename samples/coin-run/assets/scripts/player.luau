--Constants
-- player sits on layer 1, so the ground ray hits every layer except that one
local PLAYER_LAYER_MASK = 2
local ALL_LAYERS = 4294967295
local GROUND_MASK = ALL_LAYERS - PLAYER_LAYER_MASK

local MOVE_SPEED = 6
local JUMP_SPEED = 6.5
local HALF_HEIGHT = 0.5
local GROUND_PROBE = 0.15
local FALL_LIMIT = -10

local ZERO = vector.create(0, 0, 0)
local DOWN = vector.create(0, -1, 0)

local player = {}

--Functions
function player:start()
	self.spawn = transform.get_position(self.entity)
end

-- casts a short ray down from the middle of the box and ignores the player's own layer
function player:isGrounded(): boolean
	local origin: vector = transform.get_position(self.entity)
	local reach: number = HALF_HEIGHT + GROUND_PROBE
	local hit = physics.raycast(origin, DOWN, reach, GROUND_MASK)
	return hit ~= nil
end

function player:respawn()
	transform.set_position(self.entity, self.spawn)
	physics.set_velocity(self.entity, ZERO)
	log.info("player fell and respawned")
end

function player:fixed_update(dt: number)
	local position: vector = transform.get_position(self.entity)
	if position.y < FALL_LIMIT then
		self:respawn()
		return
	end

	-- physics would tip the box over, so keep it upright every step
	transform.set_rotation(self.entity, ZERO)

	local move: vector = input.axis("move")
	local current: vector = physics.velocity(self.entity)
	local verticalSpeed: number = current.y
	if input.action_pressed("jump") and self:isGrounded() then
		verticalSpeed = JUMP_SPEED
	end

	local wanted = vector.create(move.x * MOVE_SPEED, verticalSpeed, move.y * MOVE_SPEED)
	physics.set_velocity(self.entity, wanted)
end

return player
