// Trims the black lines a game keeps around its picture, measured on every frame as it plays. Shared by the bundled emulators.
#pragma once
#include <stdint.h>

struct AutoCrop
{
	// Cropped now: lines at the top and at the bottom of the picture, columns at each side (in the console's own pixels).
	int top = 0, bottom = 0, side = 0;
	// Most columns cropped at each side. 0 unless the game has side bars of its own: dark scenery is not a border.
	int maxSide = 0;
	// Most lines cropped at the top and at the bottom.
	int maxTop = LINES, maxBottom = LINES;
	// Count the frame's own rows and columns, without halving interlaced and hi-res pictures.
	bool raw = false;
	// A row or a column with no more lit pixels than this is still black.
	int noise = 0;
	// Margins past the ceiling on both sides are a cinematic letterbox. Off where the ceilings are margins measured in
	// the game: cropping up to them never reaches a letterbox's own black.
	bool keepLetterbox = true;

	// Starts at the ceilings, for margins known to be black: from there lines are only given back and taken again.
	void preset() { top = goal[0] = best[0] = maxTop; bottom = goal[1] = best[1] = maxBottom; }

	// Looks at one RGB555 frame (pitch in pixels) and returns true when the crop changed.
	bool update(const uint16_t* pixels, int pitch, int width, int height)
	{
		// Very dark counts as black: each of the three 5 bit channels below 2.
		return update(width, height, [=](int x, int y) { return (pixels[y * pitch + x] & 0x7BDE) != 0; });
	}

	// The same for any picture: lit(x, y) tells whether a pixel is brighter than very dark.
	template <class Lit> bool update(int width, int height, Lit lit)
	{
		const int ky = !raw && height > 256 ? 2 : 1, kx = !raw && width >= 512 ? 2 : 1; // interlaced and hi-res frames
		auto rowLit = [&](int y) { int n = 0; for (int x = 0; x < width; x++) if (lit(x, y) && ++n > noise) return true; return false; };
		auto colLit = [&](int x) { int n = 0; for (int y = 0; y < height; y++) if (lit(x, y) && ++n > noise) return true; return false; };

		int t = 0, b = 0, s = 0;
		while (t < (BLACK + 1) * ky && !rowLit(t)) t++;
		while (b < (BLACK + 1) * ky && !rowLit(height - 1 - b)) b++;
		t /= ky;
		b /= ky;
		// The sides are cropped alike, so one look for both.
		while (s < (BLACK + 1) * kx && !colLit(s) && !colLit(width - 1 - s)) s++;
		s /= kx;
		// Nothing to learn from a cinematic letterbox (both margins past what is ever cropped), nor from a mostly black
		// screen (a logo, a text box, a fade): past the limit above, below or at the sides, cropping would stretch it.
		const bool letterbox = keepLetterbox && t > maxTop && b > maxBottom;
		const bool learn = !letterbox && t <= BLACK && b <= BLACK && s <= BLACK;
		const int now[3] = { t < maxTop ? t : maxTop, b < maxBottom ? b : maxBottom, s < maxSide ? s : maxSide };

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
			// The remembered crop was back for no time at all (something blinks in a border): stop taking it at once.
			if (sinceBack < HELD) trusted = false;
			// Wrong soon after cropping (a dark game, a menu coming and going): be slower to crop again.
			if (sinceGrow < SETTLED) wait = wait * 2 < MAX_WAIT ? wait * 2 : MAX_WAIT;
			frames = 0;
			for (int i = 0; i < 3; i++) seen[i] = now[i];
		}
		if (sinceBack < HELD) sinceBack++;
		if (!learn) { steady = 0; return changed; }

		// Borders that were cropped before and are back (a menu closed, a new stage): cut them at once, as far as they
		// are black now, instead of waiting to learn them again.
		bool back = false;
		for (int i = 0; i < 3; i++) back = back || *crop[i] < lower(now[i], best[i]);
		steady = trusted && back ? steady + 1 : 0;
		if (steady >= QUICK)
		{
			for (int i = 0; i < 3; i++)
				if (*crop[i] < lower(now[i], best[i])) *crop[i] = goal[i] = lower(now[i], best[i]);
			steady = sinceBack = 0;
			changed = true;
		}
		if (++frames >= wait)
		{
			for (int i = 0; i < 3; i++) { goal[i] = seen[i]; seen[i] = NONE; }
			frames = 0;
		}
		bool grew = false;
		for (int i = 0; i < 3; i++)
			if (*crop[i] < goal[i]) { ++*crop[i]; changed = grew = true; } // a line per frame, not a jump
		if (grew) sinceGrow = 0;
		else if (sinceGrow < SETTLED && ++sinceGrow == SETTLED) { wait = WAIT; trusted = true; }
		// A crop that stays is worth remembering.
		if (sinceGrow == HELD)
			for (int i = 0; i < 3; i++)
				if (*crop[i] > best[i]) best[i] = *crop[i];
		return changed;
	}

private:
	static int lower(int a, int b) { return a < b ? a : b; }
	// A margin wider than this is not a border.
	static const int BLACK = 32;
	// The usual ceiling; frames to hold before cropping; frames that make a crop a good one; nothing measured yet.
	static const int LINES = 24, WAIT = 60, MAX_WAIT = 600, SETTLED = 600, NONE = 1 << 20;
	// Frames a crop stays to be remembered, and frames the borders must be back before it is cut again at once.
	static const int HELD = 120, QUICK = 8;
	int goal[3] = { 0, 0, 0 }, seen[3] = { NONE, NONE, NONE }, best[3] = { 0, 0, 0 };
	int frames = 0, wait = WAIT, sinceGrow = SETTLED, sinceBack = HELD, steady = 0;
	bool trusted = true;
};
