--Constants
local SPIN_DEGREES_PER_SECOND = 180
local PICKUP_CLIP = "ed8e1c2f-c90a-45f8-b5df-4269bb417f0e"

local coin = {}

--Functions
-- every coin counts itself in, so the total follows the scene instead of a hard-coded number.
-- the shared-state flag guards the counting because synced fields restore after start() runs,
-- while shared state is already in place; collected syncs so the flag survives migration too
function coin:start()
	net.sync(self, "collected")

	local key: string = "counted_" .. self.name
	if not state.get(key) then
		state.set(key, true)
		local total: number = state.get("coins_total") or 0
		state.set("coins_total", total + 1)
	end

	self.collected = self.collected or false
end

function coin:update(dt: number)
	local rotation: vector = transform.get_rotation(self.entity)
	local spun: number = (rotation.y + SPIN_DEGREES_PER_SECOND * dt) % 360
	transform.set_rotation(self.entity, vector.create(rotation.x, spun, rotation.z))
end

function coin:on_trigger_entered(other: number)
	if self.collected or other ~= scene.find("Player") then
		return
	end

	self.collected = true
	local collected: number = (state.get("coins") or 0) + 1
	local total: number = state.get("coins_total")
	state.set("coins", collected)
	audio.play(PICKUP_CLIP, transform.get_position(self.entity))
	log.info("coin collected (" .. collected .. "/" .. total .. ")")

	if collected == total then
		state.set("won", true)
		log.info("you win")
	end

	scene.destroy(self.entity)
end

return coin
