import gzip, struct, sys
a, b = sys.argv[1], sys.argv[2]
def load(p):
    d = gzip.open(p).read(); w, h, n = struct.unpack_from('<III', d, 0)
    return w, h, n, d[12:]
w, h, n, A = load(a); w2, h2, n2, B = load(b)
assert (w, h, n) == (w2, h2, n2), ((w, h, n), (w2, h2, n2))
fs = w * h * 4
for i in range(n):
    for k, name in ((0, 'color'), (1, 'light')):
        o = (i * 2 + k) * fs
        x, y = A[o:o + fs], B[o:o + fs]
        if x != y:
            diffs = [j for j in range(w * h) if x[j*4:j*4+4] != y[j*4:j*4+4]]
            print(f'frame {i} {name}: {len(diffs)} px differ')
            for j in diffs[:int(sys.argv[3]) if len(sys.argv) > 3 else 30]:
                print(f'  ({j % w},{j // w}) js={x[j*4:j*4+4][::-1].hex()} cs={y[j*4:j*4+4][::-1].hex()}')
            sys.exit()
print('identical')
