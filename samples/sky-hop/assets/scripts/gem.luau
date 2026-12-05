--Constants
local PICKUP_CLIP = "c3443c45-6ef3-4066-b12e-e4e2ed4c9fbd"
local BOB_HEIGHT = 0.15
local BOB_SPEED = 3
local SPIN_DEGREES = 90

local gem = {}

--Functions
function gem:start()
	self.anchor = transform.get_position(self.entity)
	self.age = 0

	-- every gem counts itself once, so the flag knows how many the level has
	local total = state.get("gems_total") or 0
	state.set("gems_total", total + 1)
end

function gem:update(dt: number)
	self.age = self.age + dt
	local lift: number = math.sin(self.age * BOB_SPEED) * BOB_HEIGHT
	transform.set_position(self.entity, vector.create(self.anchor.x, self.anchor.y + lift, self.anchor.z))
	transform.set_rotation(self.entity, vector.create(0, self.age * SPIN_DEGREES, 0))
end

function gem:on_trigger_entered(other: number)
	if scene.name(other) ~= "Player" then
		return
	end

	local collected = (state.get("gems") or 0) + 1
	state.set("gems", collected)
	local total = state.get("gems_total") or 0
	audio.play(PICKUP_CLIP)
	log.info("gem collected (" .. collected .. "/" .. total .. ")")
	scene.destroy(self.entity)
end

return gem
