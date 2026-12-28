# Change a unit or its balance

1. Edit the unit in `content/base/units`. Health and attack are per figure at level 1. Speeds and distances are in
   thousandths of a tile.
2. Check the files: `dotnet run --project src/Covenant.Cli -c Release -- validate`
3. Compare the table before and after: `dotnet run --project src/Covenant.Cli -c Release -- balance`. For whole
   campaigns use `campaigns`, with a number of games behind it, `handicaps` if you changed an income, an artifact or a
   building, `peoples` if you changed a culture or a race, `match` to compare any two peoples of your choice, and
   `wilderness` if you changed lairs or guards. All of them can run on GitHub instead of your own computer: start the
   workflow "Simulate" on your branch. It ends after two hours, so play `handicaps 400` in parts, like `part=1/4`, which
   is every fourth row, or `only=building,Smithing`. After any change to a champion, `handicaps 400 only=pays` tells
   whether an army of nothing but such heroes wins too often. `prices` measures single units, with a number of battles
   and the beginnings of their ids behind it, like `prices 400 base:elf-`. With `bow=2`, for example, it tells what a
   unit gains by better bows: `weapon`, `armour`, `bow` and `arrows` go up to 3. Behind `campaigns`, `handicaps`,
   `peoples` and `buildings`, `with:steps.bow.price=200` plays with another number for everybody. Numbers of the
   computer player are compared with `opponents`, in the same way, and those of a level of difficulty with `beginner`.
   `strength` tells how well the strength of an army says who wins. `giants` shows how many squads each large creature
   is a match for, and what it is worth, within a minute. For spells use `spells`, with a number of battles behind it
   and the names of spells, elements or faiths if you want only those. For the skills of champions use `skills`, with a
   number of games and, if you want only some of its parts, their names: `duels`, `levels`, `none`, `only`, `never`,
   `own`, `pace` and `rush`. `studies` tells what computers study at schools and how much stronger that makes their
   champions, `schools` what a school is worth at the beginning, and `paths` which
   [paths](../design/settlements.md#paths) they take and what each is worth. All three take other numbers, like
   `with:studies.first=100`, and play only some of their rows with `part=1/4` or words like `only=academy,never`.
   Compare rows of `never studies` with the same rows and `with:studyWorth=0`, where both players are the same.
   `learning` tells how fast armies of all sizes gain levels, also with other numbers like `absent=2,usual=8`, and with
   `only=trick` what somebody gets out of it who wants nothing else. After any change to lairs or guards, `lairs` [names
   what is wrong](make-a-pack.md#who-guards-a-place) with them within a few seconds.
4. Change one thing at a time, usually by 10% or less: first price, then health, then attack.
5. To see it in the game, start the program again. It reads the content only once.
6. Say in the pull request what felt wrong and what the table showed.
