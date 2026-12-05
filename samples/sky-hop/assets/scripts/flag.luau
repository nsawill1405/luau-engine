local flag = {}

--Functions
function flag:start()
	self.won = false
	self.remindedAt = -1
end

function flag:on_trigger_entered(other: number)
	if scene.name(other) ~= "Player" or self.won then
		return
	end

	local collected = state.get("gems") or 0
	local total = state.get("gems_total") or 0
	if collected >= total then
		self.won = true
		state.set("won", true)
		log.info("level complete")
		return
	end

	-- nudge once per visit, not every physics step while overlapping
	if self.remindedAt ~= collected then
		self.remindedAt = collected
		log.info("collect all gems first")
	end
end

return flag
