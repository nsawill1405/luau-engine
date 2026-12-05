--Constants
local player = {
	speed = 6,
}

--Functions
function player:start()
	print("player script running as " .. (self.name or "unnamed"))
end

function player:update(dt)
	local move = input.axis("move")
	local step = vector.create(move.x, 0, move.y) * (self.speed * dt)
	transform.translate(self.entity, step)
end

return player
