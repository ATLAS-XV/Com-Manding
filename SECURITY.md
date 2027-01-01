# Security

Please do not write the details of a security problem in a public issue. If the [Security tab](https://github.com/ATLAS-XV/Com-Manding/security) of this project shows **Report a vulnerability**, use that. If it does not, open an issue that says only that you found a security problem, without the details.

Only the newest version gets fixes. This is a hobby project, so there is no promised time for an answer.

Good to know:

- Com-Manding and its installer run with your ordinary rights and refuse to run as administrator.
- It connects only over HTTPS, and only to `ram-ming.github.io`, `darkhorizonproject.com`, `github.com`, `api.github.com` and `githubusercontent.com`. When it is sent on to another address, it checks that one too before it follows.
- The list of apps comes from the website. Whatever it says, only release files of projects of ATLAS-XV on GitHub are taken: the address is built into the program.
- Each file is compared with the size and the SHA-256 that GitHub shows for it. It stays open from that check until it has been used, so that no other program can swap it. A file without a checksum is not taken.
- The installed copy updates itself when a newer Com-Manding is out. That download goes through the same checks. A copy that was only unpacked does not update itself. A version that is not newer is not taken.
- This protects you against a damaged or swapped download. It does not protect you if someone takes over the GitHub account itself.
