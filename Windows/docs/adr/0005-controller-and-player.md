# Keep controller choice separate from player identity

People share controllers and reconnect them after sign-in. Another controller can take over navigation without transferring a game, so we tie progress to the session owner and change the active player only through an explicit player choice. Automatic controller assignment would save a step on a personal console but could send the next save to the wrong person on a shared PC.
