// clang++ -std=c++17 -O2 autocrop_test.cpp -o /tmp/autocrop_test && /tmp/autocrop_test
#include <cstdio>
#include <cstdlib>
#include <vector>
#include "autocrop.h"

static int failures = 0;
static void check(bool ok, const char* what) { printf("%s %s\n", ok ? "PASS" : "FAIL", what); failures += !ok; }

// A lit picture with black margins of top/bottom lines and left/right columns.
static std::vector<uint16_t> frame(int top, int bottom, int left = 0, int right = 0, int w = 256, int h = 224)
{
	std::vector<uint16_t> f(w * h, 0);
	for (int y = top; y < h - bottom; y++)
		for (int x = left; x < w - right; x++)
			f[y * w + x] = 0x7FFF;
	return f;
}
static bool run(AutoCrop& c, const std::vector<uint16_t>& f, int times, int w = 256, int h = 224)
{
	bool changed = false;
	for (int i = 0; i < times; i++) changed |= c.update(f.data(), w, w, h);
	return changed;
}

int main()
{
	const auto play = frame(19, 15), blank = frame(224, 0), letterbox = frame(98, 106);
	{
		AutoCrop c;
		run(c, play, 59);
		check(c.top == 0 && c.bottom == 0, "nothing is cropped before the margins have held for a second");
		run(c, play, 40);
		check(c.top == 19 && c.bottom == 15, "steady black lines are cropped");
		check(!run(c, blank, 300) && c.top == 19, "a blank screen keeps the crop");
		check(!run(c, letterbox, 300) && c.top == 19, "a cinematic letterbox keeps the crop");
		check(c.update(frame(7, 15).data(), 256, 256, 224) && c.top == 7 && c.bottom == 15, "content in a cropped line uncrops it in the same frame");
		int frames = 0;
		while (c.top < 19 && frames < 2000) { run(c, play, 1); frames++; }
		check(frames > 100 && c.top == 19, "cropping again waits longer after being wrong");
		check(c.update(frame(0, 0).data(), 256, 256, 224) && c.top == 0 && c.bottom == 0, "a full picture is not cropped at all");
	}
	{
		AutoCrop c;
		run(c, letterbox, 600);
		check(c.top == 0 && c.bottom == 0, "a letterbox is never cropped from the start");
		run(c, frame(40, 0), 200);
		check(c.top == 0 && c.bottom == 0, "black past the limit is not a border, on one side too");
		run(c, frame(24, 0), 200);
		check(c.top == 24 && c.bottom == 0, "one side is cropped by 24 lines at most");
	}
	{
		AutoCrop c;
		run(c, frame(38, 30, 0, 0, 512, 448), 200, 512, 448);
		check(c.top == 19 && c.bottom == 15, "hi-res and interlaced frames are measured in console lines");
	}
	{
		AutoCrop d;
		run(d, frame(0, 0, 16, 16), 200);
		check(d.side == 0, "the sides are left alone unless the game has side bars");
		AutoCrop c;
		c.maxSide = 16;
		run(c, frame(0, 0, 16, 20), 200);
		check(c.side == 16, "side bars are cropped alike, 16 columns at most");
		c.update(frame(0, 0, 16, 4).data(), 256, 256, 224);
		check(c.side == 4, "content at one side uncrops both");
	}
	{
		// Other cores: any pixel format, through a "is it lit" test. Genesis is 320 wide.
		AutoCrop c;
		c.maxSide = 16;
		const auto f = frame(19, 15, 8, 8, 320, 224);
		for (int i = 0; i < 200; i++) c.update(320, 224, [&](int x, int y) { return f[y * 320 + x] != 0; });
		check(c.top == 19 && c.bottom == 15 && c.side == 8, "any pixel format, and 320 columns are not hi-res");
	}
	{
		// A ceiling of its own for each edge (the game's measured margins), in the frame's own rows.
		AutoCrop c;
		c.maxTop = 12; c.maxBottom = 30; c.raw = true;
		const auto f = frame(20, 28, 0, 0, 320, 288);
		run(c, f, 200, 320, 288);
		check(c.top == 12 && c.bottom == 28, "each edge has its own ceiling, and PAL rows are not halved");
		check(!run(c, frame(40, 40, 0, 0, 320, 288), 200, 320, 288), "a letterbox bigger than both ceilings changes nothing");
		// Columns are measured by the same code on the picture turned on its side.
		AutoCrop t;
		t.maxTop = 20; t.maxBottom = 13; t.raw = true;
		const auto g = frame(0, 0, 25, 13, 320, 240);
		for (int i = 0; i < 200; i++) t.update(240, 320, [&](int x, int y) { return g[x * 320 + y] != 0; });
		check(t.top == 20 && t.bottom == 13, "the two sides can differ");
	}
	{
		// A mostly black screen (a logo, a text box) is not a bordered picture: nothing is learnt from it, on either axis.
		AutoCrop c;
		c.maxSide = 16;
		check(!run(c, frame(120, 8, 0, 0, 320, 224), 600, 320, 224), "black past the limit on one edge: the other is not cropped");
		check(!run(c, frame(8, 8, 60, 60, 320, 224), 600, 320, 224), "black past the limit on the sides: nothing is stretched");
		check(run(c, frame(27, 8, 0, 0, 320, 224), 600, 320, 224) && c.top == 24, "a border a little wider than the crop is still a border");
		AutoCrop e;
		check(!run(e, frame(28, 28, 0, 0, 320, 224), 600, 320, 224), "a narrow letterbox is still a letterbox");
		AutoCrop d;
		run(d, frame(8, 8, 0, 0, 320, 224), 200, 320, 224);
		run(d, frame(90, 90, 100, 100, 320, 224), 600, 320, 224);
		check(d.top == 8 && d.bottom == 8, "a logo after the game keeps the game's framing, no more");
	}
	{
		// A few stray pixels in a margin, when asked to ignore them.
		AutoCrop c;
		c.noise = 6;
		auto f = frame(12, 12, 0, 0, 320, 240);
		for (int x = 100; x < 104; x++) f[2 * 320 + x] = 0x7FFF;
		run(c, f, 200, 320, 240);
		check(c.top == 12 && c.bottom == 12, "a stray dot does not hold the border");
		for (int x = 100; x < 140; x++) f[2 * 320 + x] = 0x7FFF;
		run(c, f, 1, 320, 240);
		check(c.top == 2, "text in the margin still gives it back");
	}
	{
		// Ceilings that are margins measured in the game (N64): the crop starts there and only gives lines back.
		AutoCrop c;
		c.maxTop = 0; c.maxBottom = 12; c.raw = true; c.keepLetterbox = false;
		c.preset();
		check(c.top == 0 && c.bottom == 12, "a measured margin is cut from the start");
		check(!run(c, frame(40, 40, 0, 0, 320, 240), 100, 320, 240), "and stays cut on a black screen");
		run(c, frame(0, 0, 0, 0, 320, 240), 1, 320, 240);
		check(c.bottom == 0, "something drawn in it gives it back at once");
		run(c, frame(1, 13, 0, 0, 320, 240), 200, 320, 240);
		check(c.bottom == 12, "a margin a line past the measured one is cut again, black above or not");
	}
	{
		// A crop that held is remembered: borders that come back are cut at once, not after the wait.
		AutoCrop c;
		run(c, frame(19, 15, 0, 0, 256, 224), 400, 256, 224);
		check(c.top == 19 && c.bottom == 15, "the crop holds");
		run(c, frame(0, 0, 0, 0, 256, 224), 5, 256, 224);
		run(c, frame(19, 15, 0, 0, 256, 224), 10, 256, 224);
		check(c.top == 19 && c.bottom == 15, "borders seen before are cut at once");
		run(c, frame(19, 15, 0, 0, 256, 224), 200, 256, 224); // played on: a return that was right
		run(c, frame(0, 0, 0, 0, 256, 224), 5, 256, 224);
		run(c, frame(7, 24, 0, 0, 256, 224), 10, 256, 224);
		check(c.top == 7 && c.bottom == 15, "at once only as far as it is black now and was cut before");
		run(c, frame(0, 0, 0, 0, 256, 224), 5, 256, 224);
		run(c, frame(120, 8, 0, 0, 256, 224), 100, 256, 224);
		check(c.top == 0 && c.bottom == 0, "a mostly black screen brings nothing back");
	}
	{
		// Something blinking in a border: the shortcut is used once, not on every blink.
		AutoCrop c;
		run(c, frame(19, 15, 0, 0, 256, 224), 400, 256, 224);
		run(c, frame(0, 0, 0, 0, 256, 224), 30, 256, 224);
		run(c, frame(19, 15, 0, 0, 256, 224), 30, 256, 224);
		run(c, frame(0, 0, 0, 0, 256, 224), 30, 256, 224);
		run(c, frame(19, 15, 0, 0, 256, 224), 30, 256, 224);
		check(c.top == 0 && c.bottom == 0, "a shortcut that was wrong is not taken again");
	}
	{
		// N64: the measured margins are remembered from the start, so they are back right after a menu.
		AutoCrop c;
		c.maxTop = 12; c.maxBottom = 12; c.raw = true; c.keepLetterbox = false;
		c.preset();
		run(c, frame(0, 0, 0, 0, 320, 240), 5, 320, 240);
		run(c, frame(12, 12, 0, 0, 320, 240), 10, 320, 240);
		check(c.top == 12 && c.bottom == 12, "the measured margins come back at once");
	}
	{
		// Never cuts: after every frame the crop is inside that frame's margins.
		AutoCrop c;
		c.maxSide = 16;
		srand(1);
		bool inside = true;
		int t = 19, b = 15, s = 8;
		for (int i = 0; i < 20000; i++)
		{
			if (rand() % 90 == 0) { t = rand() % 30; b = rand() % 30; s = rand() % 20; }
			const auto f = frame(t, b, s, s);
			c.update(f.data(), 256, 256, 224);
			inside &= c.top <= t && c.bottom <= b && c.side <= s;
		}
		check(inside, "no frame ever loses a lit pixel");
	}
	printf("%s\n", failures ? "FAILED" : "ALL OK");
	return failures != 0;
}
