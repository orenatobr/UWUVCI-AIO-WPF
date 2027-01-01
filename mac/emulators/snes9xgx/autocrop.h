// Trims the black lines a SNES game keeps around its picture, measured on every frame as it plays.
#pragma once
#include <stdint.h>

struct AutoCrop
{
	// Cropped now: lines at the top and at the bottom of a 224 (or 239) line picture, columns at each side of a 256 one.
	int top = 0, bottom = 0, side = 0;
	// Most columns cropped at each side. 0 unless the game has side bars of its own: dark scenery is not a border.
	int maxSide = 0;

	// Looks at one RGB555 frame (pitch in pixels) and returns true when the crop changed.
	bool update(const uint16_t* pixels, int pitch, int width, int height)
	{
		const int ky = height > 256 ? 2 : 1, kx = width > 256 ? 2 : 1; // interlaced and hi-res frames
		// Very dark counts as black: each of the three 5 bit channels below 2.
		auto lit = [&](int x, int y) { return (pixels[y * pitch + x] & 0x7BDE) != 0; };
		auto rowLit = [&](int y) { for (int x = 0; x < width; x++) if (lit(x, y)) return true; return false; };
		auto colLit = [&](int x) { for (int y = 0; y < height; y++) if (lit(x, y)) return true; return false; };

		int t = 0, b = 0, s = 0;
		while (t < (LINES + 1) * ky && !rowLit(t)) t++;
		while (b < (LINES + 1) * ky && !rowLit(height - 1 - b)) b++;
		t /= ky;
		b /= ky;
		// Both margins past what is ever cropped: a blank or fading screen, or a cinematic letterbox. Nothing to learn.
		const bool learn = t <= LINES || b <= LINES;
		// The sides are cropped alike, so one look for both.
		while (s < maxSide * kx && !colLit(s) && !colLit(width - 1 - s)) s++;
		const int now[3] = { t < LINES ? t : LINES, b < LINES ? b : LINES, s / kx };

		int* crop[3] = { &top, &bottom, &side };
		bool changed = false, cut = false;
		for (int i = 0; i < 3; i++)
		{
			if (learn && now[i] < seen[i]) seen[i] = now[i];
			if (now[i] < goal[i]) goal[i] = now[i];
			// Something is drawn where the picture is cropped: give it back before this frame is shown.
			if (*crop[i] > now[i]) { *crop[i] = now[i]; changed = cut = true; }
		}
		if (cut)
		{
			// Wrong soon after cropping (a dark game, a menu coming and going): be slower to crop again.
			if (sinceGrow < SETTLED) wait = wait * 2 < MAX_WAIT ? wait * 2 : MAX_WAIT;
			frames = 0;
			for (int i = 0; i < 3; i++) seen[i] = now[i];
		}
		if (!learn) return changed;
		if (++frames >= wait)
		{
			for (int i = 0; i < 3; i++) { goal[i] = seen[i]; seen[i] = LINES; }
			frames = 0;
		}
		bool grew = false;
		for (int i = 0; i < 3; i++)
			if (*crop[i] < goal[i]) { ++*crop[i]; changed = grew = true; } // a line per frame, not a jump
		if (grew) sinceGrow = 0;
		else if (sinceGrow < SETTLED && ++sinceGrow == SETTLED) wait = WAIT;
		return changed;
	}

private:
	// At most this is cropped; frames to hold before cropping; frames that make a crop a good one.
	static const int LINES = 24, WAIT = 60, MAX_WAIT = 600, SETTLED = 600;
	int goal[3] = { 0, 0, 0 }, seen[3] = { LINES, LINES, LINES };
	int frames = 0, wait = WAIT, sinceGrow = SETTLED;
};
