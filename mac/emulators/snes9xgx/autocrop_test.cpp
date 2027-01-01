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
		check(c.top == 24 && c.bottom == 0, "one side is cropped by 24 lines at most");
	}
	{
		AutoCrop c;
		run(c, frame(38, 30, 0, 0, 512, 448), 200, 512, 448);
		check(c.top == 19 && c.bottom == 15, "hi-res and interlaced frames are measured in SNES lines");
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
