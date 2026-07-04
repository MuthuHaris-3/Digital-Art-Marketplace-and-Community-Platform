/**
 * Reels Feed Manager
 */
let reelsData = [];
let currentReelsIndex = 0;
let intersectionObserver = null;

async function openReelsFeed(startingPostId = null, postType = 'Reel', userId = null) {
    const overlay = document.getElementById('reelsFeedOverlay');
    const container = document.getElementById('reelsContainer');
    
    // Show overlay
    overlay.style.display = 'flex';
    document.body.style.overflow = 'hidden'; // Prevent main page scroll
    
    // Clear previous
    container.innerHTML = `<div style="color:white; text-align:center; padding-top:100px;">Loading ${postType === 'Reel' ? 'Reels' : 'Videos'}...</div>`;
    
    try {
        let url = `/Post/GetReelsFeed?startingPostId=${startingPostId || ''}&postType=${postType}`;
        if (userId) {
            url += `&userId=${userId}`;
        }
        
        const response = await fetch(url);
        const data = await response.json();
        
        if (data.success) {
            reelsData = data.reels;
            renderReels();
            setupObserver();
        } else {
            container.innerHTML = `<div style="color:white; text-align:center; padding-top:100px;">Failed to load ${postType.toLowerCase()}s.</div>`;
        }
    } catch (err) {
        console.error(`Error loading ${postType} feed:`, err);
        container.innerHTML = `<div style="color:white; text-align:center; padding-top:100px;">Error loading ${postType.toLowerCase()}s.</div>`;
    }
}

function closeReelsFeed() {
    const overlay = document.getElementById('reelsFeedOverlay');
    overlay.style.display = 'none';
    document.body.style.overflow = '';
    
    // Stop all videos
    const videos = overlay.querySelectorAll('video');
    videos.forEach(v => v.pause());

    // Close drawer
    const drawer = document.getElementById('reelsCommentsDrawer');
    if (drawer) drawer.classList.remove('open');
    currentReelsPostId = null;
}

function renderReels() {
    const container = document.getElementById('reelsContainer');
    container.innerHTML = '';
    
    reelsData.forEach((reel, index) => {
        const reelEl = document.createElement('div');
        reelEl.className = 'reel-slide';
        reelEl.dataset.id = reel.postId;
        
        reelEl.innerHTML = `
            <div class="reel-video-wrapper">
                <video src="${reel.videoUrl}" loop playsinline></video>
                
                <div class="reel-info">
                    <div class="reel-user" onclick="window.location.href='/Profile?userId=${reel.userId}'">
                        <img src="${reel.artistProfileImage}" class="reel-user-img" alt="${reel.artistName}">
                        <span class="reel-username">${reel.artistName}</span>
                        ${reel.isFollowing ? '' : `<button class="reel-follow-btn" onclick="toggleFollowReel(event, ${reel.userId})">Follow</button>`}
                    </div>
                    <div class="reel-title">${reel.title}</div>
                    <div class="reel-desc">${reel.description}</div>
                </div>

                <div class="reel-actions">
                    <div class="reel-action-item">
                        <button class="reel-action-btn ${reel.isLiked ? 'liked' : ''}" onclick="toggleLikeReel(this, ${reel.postId})">
                            <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M20.84 4.61a5.5 5.5 0 0 0-7.78 0L12 5.67l-1.06-1.06a5.5 5.5 0 0 0-7.78 7.78l1.06 1.06L12 21.23l7.78-7.78 1.06-1.06a5.5 5.5 0 0 0 0-7.78z"></path></svg>
                        </button>
                        <span class="like-count">${reel.likesCount}</span>
                    </div>
                    
                    <div class="reel-action-item">
                        <button class="reel-action-btn" onclick="toggleCommentsDrawer(${reel.postId})">
                            <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M21 11.5a8.38 8.38 0 0 1-.9 3.8 8.5 8.5 0 0 1-7.6 4.7 8.38 8.38 0 0 1-3.8-.9L3 21l1.9-5.7a8.38 8.38 0 0 1-.9-3.8 8.5 8.5 0 0 1 4.7-7.6 8.38 8.38 0 0 1 3.8-.9h.5a8.48 8.48 0 0 1 8 8v.5z"></path></svg>
                        </button>
                        <span class="comments-count">${reel.commentsCount}</span>
                    </div>

                    <div class="reel-action-item">
                        <button class="reel-action-btn" onclick="shareReel(${reel.postId})">
                            <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="18" cy="5" r="3"></circle><circle cx="6" cy="12" r="3"></circle><circle cx="18" cy="19" r="3"></circle><line x1="8.59" y1="13.51" x2="15.42" y2="17.49"></line><line x1="15.41" y1="6.51" x2="8.59" y2="10.49"></line></svg>
                        </button>
                        <span>Share</span>
                    </div>

                    ${reel.userId == currentUserId ? `
                    <div class="reel-action-item" style="position: relative;">
                        <button class="reel-action-btn" onclick="toggleReelPostOptions(event, ${reel.postId})">
                            <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="1"></circle><circle cx="12" cy="5" r="1"></circle><circle cx="12" cy="19" r="1"></circle></svg>
                        </button>
                        <div class="reel-post-options-dropdown" id="reelPostOptions-${reel.postId}">
                            <a href="/Post/Edit/${reel.postId}" class="menu-item">Edit</a>
                            <button class="menu-item danger" onclick="deleteReelPost(${reel.postId})">Delete</button>
                        </div>
                    </div>
                    ` : ''}
                </div>
            </div>
        `;
        
        container.appendChild(reelEl);
    });
}

function setupObserver() {
    if (intersectionObserver) intersectionObserver.disconnect();

    const options = {
        root: document.getElementById('reelsContainer'),
        threshold: 0.6
    };

    intersectionObserver = new IntersectionObserver((entries) => {
        entries.forEach(entry => {
            const video = entry.target.querySelector('video');
            if (entry.isIntersecting) {
                video.play().catch(e => {
                    console.log("Autoplay prevented, muting and trying again...");
                    video.muted = true;
                    video.play();
                });

                // Track view if not already tracked
                if (!entry.target.dataset.viewTracked) {
                    const postId = entry.target.dataset.id;
                    if (postId) {
                        fetch('/Post/TrackView', {
                            method: 'POST',
                            headers: { 'Content-Type': 'application/json' },
                            body: JSON.stringify({ PostId: parseInt(postId), IncrementView: true })
                        }).catch(err => console.error("Failed to track reel view:", err));
                        entry.target.dataset.viewTracked = "true";
                    }
                }
            } else {
                video.pause();
                video.currentTime = 0;
            }
        });
    }, options);

    document.querySelectorAll('.reel-slide').forEach(slide => {
        intersectionObserver.observe(slide);
    });
}

/**
 * Interactions
 */
async function toggleLikeReel(btn, postId) {
    try {
        const response = await fetch(`/Profile/ToggleLike?postId=${postId}`, { method: 'POST' });
        const data = await response.json();
        
        if (data.success) {
            btn.classList.toggle('liked', data.isLiked);
            const countEl = btn.parentNode.querySelector('.like-count');
            if (countEl) countEl.innerText = data.likeCount;
        }
    } catch (err) {
        console.error("Error liking reel:", err);
    }
}

async function toggleFollowReel(e, userId) {
    e.stopPropagation();
    try {
        const response = await fetch(`/Profile/ToggleFollow?targetUserId=${userId}`, { method: 'POST' });
        const data = await response.json();
        if (data.success) {
            e.target.style.display = 'none'; // Hide follow button after success
        }
    } catch (err) {
        console.error("Error following user from reel:", err);
    }
}

async function toggleCommentsDrawer(postId = null) {
    const drawer = document.getElementById('reelsCommentsDrawer');
    if (!postId || (drawer.classList.contains('open') && currentReelsPostId === postId)) {
        drawer.classList.remove('open');
        currentReelsPostId = null;
        return;
    }

    currentReelsPostId = postId;
    drawer.classList.add('open');
    
    // Clear and show loading
    const list = document.getElementById('reelsCommentsList');
    list.innerHTML = '<div style="color:white;text-align:center;padding:20px;">Loading comments...</div>';
    
    try {
        const response = await fetch(`/Profile/GetPostDetails?postId=${postId}&_t=${Date.now()}`);
        const data = await response.json();
        
        if (data.success) {
            const postOwnerId = data.post.userId;
            renderReelComments(postId, data.comments, postOwnerId);
        } else {
            list.innerHTML = '<div style="color:white;text-align:center;padding:20px;">Failed to load comments.</div>';
        }
    } catch (err) {
        console.error("Error loading reel comments:", err);
        list.innerHTML = '<div style="color:white;text-align:center;padding:20px;">Error loading comments.</div>';
    }
}

let activeParentCommentId = null;

function renderReelComments(postId, comments, postOwnerId) {
    const list = document.getElementById('reelsCommentsList');
    if (!comments || comments.length === 0) {
        list.innerHTML = '<div style="color:white;text-align:center;padding:20px;opacity:0.5;">No comments yet. Be the first to comment!</div>';
        return;
    }

    // Separate parents and replies
    const parents = comments.filter(c => !c.parentCommentId);
    const repliesMap = {};
    comments.filter(c => c.parentCommentId).forEach(r => {
        if (!repliesMap[r.parentCommentId]) repliesMap[r.parentCommentId] = [];
        repliesMap[r.parentCommentId].push(r);
    });

    list.innerHTML = parents.map(c => renderSingleComment(c, repliesMap[c.commentId] || [], postOwnerId, postId)).join('');
}

function renderSingleComment(c, replies, postOwnerId, postId, isReply = false) {
    const isAuthor = currentUserId === c.userId;
    const isPostOwner = currentUserId === postOwnerId;
    const authorLiked = c.isLikedByAuthor;
    const isPinned = c.isPinned;
    
    return `
        <div class="reel-comment-wrapper ${isReply ? 'is-reply' : ''} ${isPinned ? 'is-pinned' : ''}">
            <div class="reel-comment-item" data-comment-id="${c.commentId}">
                <img src="${c.userProfileImage || c.profileImage || '/images/lego_avatars/lego_1.png'}" class="comment-user-img" alt="${c.userName}">
                <div class="comment-content">
                    <div class="comment-main">
                        <span class="comment-user-name">${c.userName}</span>
                        ${isPinned ? `<span class="pinned-badge"><svg width="10" height="10" viewBox="0 0 24 24" fill="currentColor"><path d="M12 2C10.34 2 9 3.34 9 5c0 .73.27 1.4.71 1.94L7.42 16H6v2h5v5l1-1 1 1v-5h5v-2h-1.42l-2.29-9.06c.44-.54.71-1.21.71-1.94 0-1.66-1.34-3-3-3z"></path></svg> Pinned</span>` : ''}
                        <span class="comment-text">${c.commentText}</span>
                    </div>
                    <div class="comment-footer">
                        <span class="comment-time">${c.createdAt || 'Just now'}</span>
                        <span class="comment-likes-count">${c.likesCount > 0 ? c.likesCount + ' likes' : ''}</span>
                        <div class="comment-actions">
                            <span class="comment-action like-btn ${c.isLiked ? 'liked' : ''}" onclick="toggleCommentLike(${c.commentId}, this)">
                                <svg width="12" height="12" viewBox="0 0 24 24" fill="${c.isLiked ? 'currentColor' : 'none'}" stroke="currentColor" stroke-width="2"><path d="M20.84 4.61a5.5 5.5 0 0 0-7.78 0L12 5.67l-1.06-1.06a5.5 5.5 0 0 0-7.78 7.78l1.06 1.06L12 21.23l7.78-7.78 1.06-1.06a5.5 5.5 0 0 0 0-7.78z"></path></svg>
                            </span>
                            <span class="comment-action" onclick="prepareReply(${c.commentId}, '${c.userName}')">Reply</span>
                        </div>
                        ${authorLiked ? `
                            <div class="author-liked-badge" title="Liked by author">
                                <div class="author-avatar-wrapper">
                                    <img src="${c.postOwnerProfileImage || '/images/lego_avatars/lego_1.png'}" class="author-mini-img">
                                    <div class="author-heart-overlay">
                                        <svg width="8" height="8" viewBox="0 0 24 24" fill="white"><path d="M20.84 4.61a5.5 5.5 0 0 0-7.78 0L12 5.67l-1.06-1.06a5.5 5.5 0 0 0-7.78 7.78l1.06 1.06L12 21.23l7.78-7.78 1.06-1.06a5.5 5.5 0 0 0 0-7.78z"></path></svg>
                                    </div>
                                </div>
                            </div>
                        ` : ''}
                        
                        <div class="comment-more-options">
                            <button class="more-btn" onclick="toggleCommentMenu(event, ${c.commentId})">
                                <svg width="16" height="16" viewBox="0 0 24 24" fill="currentColor"><path d="M12 8c1.1 0 2-.9 2-2s-.9-2-2-2-2 .9-2 2 .9 2 2 2zm0 2c-1.1 0-2 .9-2 2s.9 2 2 2 2-.9 2-2-.9-2-2-2zm0 6c-1.1 0-2 .9-2 2s.9 2 2 2 2-.9 2-2-.9-2-2-2z"></path></svg>
                            </button>
                            <div class="comment-menu" id="menu-${c.commentId}">
                                ${isAuthor ? `<div class="menu-item" onclick="editReelComment(${c.commentId}, '${c.commentText.replace(/'/g, "\\'")}')">Edit</div>` : ''}
                                ${(isAuthor || isPostOwner) ? `<div class="menu-item delete" onclick="deleteReelComment(${c.commentId}, ${postId})">Delete</div>` : ''}
                                ${isPostOwner ? `<div class="menu-item pin-action" onclick="togglePinComment(${c.commentId}, ${postId})">${isPinned ? 'Unpin' : 'Pin'}</div>` : ''}
                            </div>
                        </div>
                    </div>
                </div>
            </div>
            ${replies.length > 0 ? `
                <div class="replies-container">
                    ${replies.map(r => renderSingleComment(r, [], postOwnerId, postId, true)).join('')}
                </div>
            ` : ''}
        </div>
    `;
}

function toggleCommentMenu(event, commentId) {
    event.stopPropagation();
    const menu = document.getElementById(`menu-${commentId}`);
    const allMenus = document.querySelectorAll('.comment-menu');
    allMenus.forEach(m => {
        if (m.id !== `menu-${commentId}`) m.classList.remove('show');
    });
    menu.classList.toggle('show');
}

// Close menus on click outside
document.addEventListener('click', () => {
    document.querySelectorAll('.comment-menu').forEach(m => m.classList.remove('show'));
});

async function toggleCommentLike(commentId, btn) {
    try {
        const response = await fetch('/Profile/ToggleCommentLike', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ commentId })
        });
        const data = await response.json();
        if (data.success) {
            btn.classList.toggle('liked', data.isLiked);
            const svg = btn.querySelector('svg');
            if (svg) svg.setAttribute('fill', data.isLiked ? 'currentColor' : 'none');
            
            const countEl = btn.closest('.comment-footer').querySelector('.comment-likes-count');
            if (countEl) {
                countEl.innerText = data.likesCount > 0 ? data.likesCount + ' likes' : '';
            }
        } else {
            console.error("Failed to toggle like:", data.message);
        }
    } catch (err) {
        console.error("Error toggling comment like:", err);
    }
}

async function togglePinComment(commentId, postId) {
    try {
        const response = await fetch('/Profile/TogglePinComment', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ commentId })
        });
        const data = await response.json();
        if (data.success) {
            // Refresh comments to update order
            toggleCommentsDrawer(postId);
        } else {
            alert(data.message || "Failed to pin comment");
        }
    } catch (err) {
        console.error("Error pinning comment:", err);
    }
}

async function editReelComment(commentId, oldText) {
    const newText = prompt("Edit your comment:", oldText);
    if (!newText || newText === oldText) return;

    try {
        const response = await fetch('/Profile/EditComment', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ commentId, commentText: newText })
        });
        const data = await response.json();
        if (data.success) {
            const commentItem = document.querySelector(`.reel-comment-item[data-comment-id="${commentId}"]`);
            if (commentItem) {
                const textEl = commentItem.querySelector('.comment-text');
                if (textEl) textEl.innerText = newText;
                
                // Update onclick with new text for future edits
                const editBtn = commentItem.querySelector('.comment-action.edit');
                if (editBtn) editBtn.setAttribute('onclick', `editReelComment(${commentId}, '${newText.replace(/'/g, "\\'")}')`);
            }
        } else {
            alert(data.message || "Failed to edit comment");
        }
    } catch (err) {
        console.error("Error editing comment:", err);
    }
}

async function deleteReelComment(commentId, postId) {
    if (!confirm("Are you sure you want to delete this comment?")) return;

    try {
        const response = await fetch('/Profile/DeleteComment', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ commentId })
        });
        const data = await response.json();
        if (data.success) {
            const commentItem = document.querySelector(`.reel-comment-item[data-comment-id="${commentId}"]`);
            if (commentItem) commentItem.remove();
            
            // Update comment count
            updateSlideCommentCount(postId, -1);
            
            // If list empty, show placeholder
            const list = document.getElementById('reelsCommentsList');
            if (list.children.length === 0) {
                list.innerHTML = '<div style="color:white;text-align:center;padding:20px;opacity:0.5;">No comments yet. Be the first to comment!</div>';
            }
        } else {
            alert(data.message || "Failed to delete comment");
        }
    } catch (err) {
        console.error("Error deleting comment:", err);
    }
}

let currentReelsPostId = null;
async function submitReelComment() {
    const input = document.getElementById('reelCommentInput');
    const text = input.value.trim();
    const postId = currentReelsPostId;
    const parentId = activeParentCommentId;
    
    if (!text || !postId) return;

    // Prevent double submission
    const btn = document.querySelector('.reels-comments-drawer .comments-input-area button');
    if (btn) btn.disabled = true;

    try {
        const response = await fetch('/Profile/AddComment', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ 
                PostId: postId, 
                CommentText: text,
                ParentCommentId: parentId 
            })
        });
        const data = await response.json();
        
        if (data.success) {
            input.value = '';
            input.placeholder = "Add a comment...";
            activeParentCommentId = null;

            // Refresh comments
            toggleCommentsDrawer(postId);
            // Update the comment count in the slide UI
            updateSlideCommentCount(postId, 1);
        } else {
            alert(data.message || "Failed to add comment");
        }
    } catch (err) {
        console.error("Error submitting reel comment:", err);
    } finally {
        if (btn) btn.disabled = false;
    }
}

function updateSlideCommentCount(postId, change) {
    const slide = document.querySelector(`.reel-slide[data-id="${postId}"]`);
    if (slide) {
        const countEl = slide.querySelector('.comments-count');
        if (countEl) {
            let count = parseInt(countEl.innerText) || 0;
            countEl.innerText = count + change;
        }
    }
}

function shareReel(postId) {
    const url = window.location.origin + "/Home/Index?postId=" + postId;
    if (navigator.share) {
        navigator.share({
            title: 'Check out this Reel on HE(ART)',
            url: url
        });
    } else {
        navigator.clipboard.writeText(url);
        alert("Link copied to clipboard!");
    }
}

// --- Reel Post Options (Edit/Delete) ---
function toggleReelPostOptions(event, postId) {
    if (event) event.stopPropagation();
    const dropdown = document.getElementById(`reelPostOptions-${postId}`);
    if (!dropdown) return;

    const isOpen = dropdown.style.display === 'block';

    // Close all open dropdowns first
    document.querySelectorAll('.reel-post-options-dropdown').forEach(d => {
        d.style.display = 'none';
    });

    // Toggle the clicked one
    if (!isOpen) {
        dropdown.style.display = 'block';
    }
}

// Close options menu when clicking anywhere else
document.addEventListener('click', function(e) {
    document.querySelectorAll('.reel-post-options-dropdown').forEach(d => {
        d.style.display = 'none';
    });
});

async function deleteReelPost(postId) {
    if (!confirm('Are you sure you want to delete this reel? This cannot be undone.')) return;

    try {
        const form = document.createElement('form');
        form.method = 'POST';
        form.action = `/Post/Delete/${postId}`;
        document.body.appendChild(form);
        form.submit();
    } catch (error) {
        console.error('Error deleting reel:', error);
        alert('An error occurred. Please try again.');
    }
}
