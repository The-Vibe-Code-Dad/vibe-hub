# Target Grayjay playback by the loaded video

Windows audio activity cannot distinguish a silent video from a paused one, and a global media key can control another app. The TV view reports playback state and a temporary identifier through the existing local Grayjay connection, and acknowledges short-lived play or pause requests for that item. When reports expire, automatic pairing and remote playback wait for fresh information, leaving direct controls available.
