NASCAR '15 SOUNDS (optional)

Darrell Waltrip's "Boogity, boogity, boogity" at the green flag, and NASCAR '15's own tire pop and flat tire
flapping. They are not in this download: this tool takes them out of YOUR OWN copy of NASCAR '15 (PC) and puts them
where NH5 Enhancements plays them. NASCAR '15 has to be installed while the tool runs; nothing in it is changed.

First install NH5 Enhancements and start Heat 5 once. Then, with Heat 5 closed:

  Windows:           double-click get-nascar15-sounds.bat
  Linux/Steam Deck:  open a terminal in this folder:  python3 get-nascar15-sounds.py

Both games are found in your Steam libraries. If one is somewhere else, the Windows version asks for its folder; on
Linux give both:  python3 get-nascar15-sounds.py "/path/NASCAR 15" "/path/NASCAR Heat 5"

Remove them again:  get-nascar15-sounds.bat -Remove   or   python3 get-nascar15-sounds.py --remove
Only turn the start calls off:  start_call = off in H5TrackLoader\pit_road.txt
Which call plays where, and how loud:  H5TrackLoader\sounds\start_call\calls.txt

Without NASCAR '15 there are no start calls, and the tire pop is put together from Heat 5's own sounds.
Please keep the sounds to yourself: they belong to the makers of NASCAR '15.
