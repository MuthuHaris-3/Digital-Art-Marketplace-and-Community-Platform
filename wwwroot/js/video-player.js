/* Custom Video Player Logic */
function initHeartVideoPlayer(container) {
    if (container.dataset.initialized === "true") return;

    const video = container.querySelector('video');
    const playPauseBtn = container.querySelector('.play-pause');
    const progressArea = container.querySelector('.progress-area');
    const progressBar = container.querySelector('.progress-bar');
    const currentTimeEl = container.querySelector('.current-time');
    const durationEl = container.querySelector('.total-duration');
    const muteBtn = container.querySelector('.mute-btn');
    const volumeSlider = container.querySelector('.volume-slider');
    const fullscreenBtn = container.querySelector('.fullscreen-btn');
    const overlayPlay = container.querySelector('.video-overlay-play');

    // Icons
    const playIcon = `<svg fill="white" width="20" height="20" viewBox="0 0 24 24"><path d="M8 5v14l11-7z"/></svg>`;
    const pauseIcon = `<svg fill="white" width="20" height="20" viewBox="0 0 24 24"><path d="M6 19h4V5H6v14zm8-14v14h4V5h-4z"/></svg>`;
    const volumeIcon = `<svg fill="white" width="20" height="20" viewBox="0 0 24 24"><path d="M3 9v6h4l5 5V4L7 9H3zm13.5 3c0-1.77-1.02-3.29-2.5-4.03v8.05c1.48-.73 2.5-2.25 2.5-4.02z"/></svg>`;
    const muteIcon = `<svg fill="white" width="20" height="20" viewBox="0 0 24 24"><path d="M16.5 12c0-1.77-1.02-3.29-2.5-4.03v2.21l2.45 2.45c.03-.2.05-.41.05-.63zm2.5 0c0 .94-.2 1.82-.54 2.64l1.51 1.51C20.63 14.91 21 13.5 21 12c0-4.28-2.99-7.86-7-8.77v2.06c2.89.86 5 3.54 5 6.71zM4.27 3L3 4.27 7.73 9H3v6h4l5 5v-6.73l4.25 4.25c-.67.52-1.42.93-2.25 1.18v2.06c1.38-.31 2.63-.95 3.69-1.81L19.73 21 21 19.73l-9-9L4.27 3zM12 4L9.91 6.09 12 8.18V4z"/></svg>`;

    const trimStart = parseFloat(container.dataset.trimStart) || 0;
    const trimEnd = parseFloat(container.dataset.trimEnd) || 0;
    const isAutoplay = container.dataset.autoplay === "true";

    // Initialize state
    if (isAutoplay) {
        video.muted = true;
        video.play().catch(err => console.log("Autoplay blocked:", err));
        container.classList.remove('paused');
        if (playPauseBtn) playPauseBtn.innerHTML = pauseIcon;
    } else {
        container.classList.add('paused');
        if (playPauseBtn) playPauseBtn.innerHTML = playIcon;
    }

    // Toggle Play/Pause
    function togglePlay(e) {
        if (e) {
            e.preventDefault();
            e.stopPropagation();
        }
        
        if (video.paused) {
            if (trimStart > 0 && video.currentTime < trimStart) {
                video.currentTime = trimStart;
            }
            video.play();
            if (playPauseBtn) playPauseBtn.innerHTML = pauseIcon;
            container.classList.remove('paused');
            
            // Track view if not already tracked
            if (!container.dataset.viewTracked) {
                const postId = container.dataset.postId;
                if (postId) {
                    fetch('/Post/TrackView', {
                        method: 'POST',
                        headers: { 'Content-Type': 'application/json' },
                        body: JSON.stringify({ PostId: parseInt(postId), IncrementView: true })
                    }).catch(err => console.error("Failed to track view:", err));
                    container.dataset.viewTracked = "true";
                }
            }

            // If it was muted for autoplay, unmute on first real click
            if (video.muted) {
                video.muted = false;
                if (video.volume === 0) video.volume = 1;
                if (volumeSlider) volumeSlider.value = video.volume;
                if (muteBtn) muteBtn.innerHTML = volumeIcon;
            }
        } else {
            video.pause();
            if (playPauseBtn) playPauseBtn.innerHTML = playIcon;
            container.classList.add('paused');
        }
    }

    // Update Progress
    video.addEventListener('timeupdate', e => {
        const { currentTime } = e.target;

        // Loop or stop logic for trimmed videos
        if (trimEnd > 0 && currentTime >= trimEnd) {
            video.currentTime = trimStart > 0 ? trimStart : 0;
            // For reels/vids in feed, we usually loop
            video.play();
            return;
        }

        if (progressBar) {
            const effectiveDuration = (trimEnd > 0 ? trimEnd : video.duration) - (trimStart > 0 ? trimStart : 0);
            const effectiveCurrentTime = currentTime - trimStart;
            let percent = (effectiveCurrentTime / effectiveDuration) * 100;
            progressBar.style.width = `${percent}%`;
        }

        // Update Time Texts
        if (currentTimeEl) {
            const effectiveCurrentTime = currentTime - trimStart;
            currentTimeEl.innerText = formatTime(effectiveCurrentTime);
        }
    });

    video.addEventListener('loadeddata', e => {
        if (trimStart > 0) {
            video.currentTime = trimStart;
        }
        const effectiveDuration = (trimEnd > 0 ? trimEnd : video.duration) - (trimStart > 0 ? trimStart : 0);
        if (durationEl) durationEl.innerText = formatTime(effectiveDuration);
    });

    video.addEventListener('ended', () => {
        // Track watch time on completion
        const postId = container.dataset.postId;
        const duration = Math.floor(video.duration);
        if (postId && duration > 0) {
            fetch('/Post/TrackView', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ PostId: parseInt(postId), Duration: duration, IncrementView: false })
            }).catch(err => console.error("Failed to track watch time:", err));
        }

        // Automatically loop all videos/reels
        video.currentTime = trimStart;
        video.play();
    });

    // Seek Logic
    if (progressArea) {
        progressArea.addEventListener('click', e => {
            let timelineWidth = progressArea.clientWidth;
            const effectiveDuration = (trimEnd > 0 ? trimEnd : video.duration) - (trimStart > 0 ? trimStart : 0);
            video.currentTime = trimStart + (e.offsetX / timelineWidth) * effectiveDuration;
        });
    }

    // Volume Logic
    if (volumeSlider) {
        volumeSlider.addEventListener('input', e => {
            video.volume = e.target.value;
            video.muted = (video.volume == 0);
            if (muteBtn) muteBtn.innerHTML = (video.volume == 0) ? muteIcon : volumeIcon;
        });
    }

    if (muteBtn) {
        muteBtn.addEventListener('click', (e) => {
            e.stopPropagation();
            if (video.muted || video.volume == 0) {
                video.muted = false;
                video.volume = 1;
                if (volumeSlider) volumeSlider.value = 1;
                muteBtn.innerHTML = volumeIcon;
            } else {
                video.muted = true;
                video.volume = 0;
                if (volumeSlider) volumeSlider.value = 0;
                muteBtn.innerHTML = muteIcon;
            }
        });
    }

    // Fullscreen
    if (fullscreenBtn) {
        fullscreenBtn.addEventListener('click', (e) => {
            e.stopPropagation();
            
            const postId = container.dataset.postId;
            const postType = container.dataset.postType;

            // If it's a Reel, open the specialized Reels Feed
            if (postType === 'Reel' && typeof openReelsFeed === 'function') {
                // Pause current video
                video.pause();
                if (playPauseBtn) playPauseBtn.innerHTML = playIcon;
                container.classList.add('paused');
                
                openReelsFeed(postId);
                return;
            }

            if (!document.fullscreenElement) {
                container.requestFullscreen();
            } else {
                document.exitFullscreen();
            }
        });
    }

    // Event Listeners
    if (playPauseBtn) playPauseBtn.addEventListener('click', togglePlay);
    video.addEventListener('click', togglePlay);
    if (overlayPlay) overlayPlay.addEventListener('click', togglePlay);

    // Instagram style double tap to like
    let lastTap = 0;
    container.addEventListener('touchend', (e) => {
        const now = Date.now();
        if (now - lastTap < 300) {
            const card = container.closest('.post-card');
            if (card) {
                const likeBtn = card.querySelector('.action-btn[onclick*="toggleLike"]');
                if (likeBtn && !likeBtn.classList.contains('liked')) {
                    likeBtn.click();
                }
            }
        }
        lastTap = now;
    });

    function formatTime(time) {
        if (isNaN(time)) return "0:00";
        let seconds = Math.floor(time % 60);
        let minutes = Math.floor(time / 60) % 60;
        seconds = seconds < 10 ? `0${seconds}` : seconds;
        return `${minutes}:${seconds}`;
    }

    container.dataset.initialized = "true";
}

// Global initialization helper
function initializeHeartPlayers() {
    document.querySelectorAll('.video-player-container').forEach(container => {
        initHeartVideoPlayer(container);
    });
}
