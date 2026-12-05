local controller = {
	speed = 6,
}

function controller.update(self, input, dt)
	local x = (input.moveRight and 1 or 0) - (input.moveLeft and 1 or 0)
	local z = (input.moveForward and 1 or 0) - (input.moveBackward and 1 or 0)
	local length = math.sqrt(x * x + z * z)
	if length > 0 then
		x /= length
		z /= length
	end

	return {
		x = x * self.speed * dt,
		y = 0,
		z = z * self.speed * dt,
	}
end

return controller
