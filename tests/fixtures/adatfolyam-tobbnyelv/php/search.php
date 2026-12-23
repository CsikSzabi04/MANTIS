<?php
$conn = mysqli_connect('localhost', 'app', '', 'shop');
$q = $_GET['q'];
$sql = "SELECT * FROM products WHERE name LIKE '%$q%'";
$res = mysqli_query($conn, $sql); // RES: sql.injection
$id = intval($_GET['id']);
mysqli_query($conn, "SELECT * FROM products WHERE id = $id");
$safe = mysqli_real_escape_string($conn, $_GET['name']);
mysqli_query($conn, "SELECT * FROM users WHERE name = '$safe'");
$stmt = $conn->prepare('SELECT * FROM users WHERE email = ?');
$stmt->bind_param('s', $_POST['email']);
echo "<h1>Találatok: " . $_GET['q'] . "</h1>"; // RES: inj.xss
echo htmlspecialchars($_GET['q'], ENT_QUOTES);
?>
<p>Keresés: <?= $q ?></p> <!-- RES: inj.xss -->
<p><?= htmlspecialchars($q) ?></p>
<?php
$host = $_POST['host'];
system("ping -c 1 " . $host); // RES: inj.command
system("ping -c 1 " . escapeshellarg($host));
$out = `nslookup $host`; // RES: inj.command
$page = $_GET['page'];
include "pages/" . $page . ".php"; // RES: inj.include
$allowed = ['home', 'about'];
if (in_array($page, $allowed, true)) { include "pages/$page.php"; }
$file = $_GET['file'];
readfile("/var/www/files/" . $file); // RES: inj.path
readfile("/var/www/files/" . basename($file));
$next = $_GET['next'];
header("Location: " . $next); // RES: inj.redirect
header("Location: /home");
$data = unserialize($_COOKIE['cart']); // RES: inj.deserialize
$data2 = unserialize($_COOKIE['cart'], ['allowed_classes' => false]);
eval('$x = ' . $_POST['expr'] . ';'); // RES: inj.code
$ch = curl_init($_GET['url']); // RES: inj.ssrf

function find_user($db, $name) {
    return $db->query("SELECT * FROM users WHERE name = '" . $name . "'"); // RES: sql.injection
}
find_user($conn, $_GET['user']);

class ProductController extends Controller {
    public function show(Request $request) {
        $sort = $request->input('sort');
        return DB::select("SELECT * FROM products ORDER BY " . $sort); // RES: sql.injection
    }
    public function list(Request $request) {
        $n = $request->integer('page');
        return DB::select("SELECT * FROM products LIMIT 20 OFFSET " . ($n * 20));
    }
}
$cb = function () use ($q) { return mysqli_query($GLOBALS['conn'], "SELECT '$q'"); }; // RES: sql.injection
$esc = mysqli_real_escape_string($conn, $_GET['uid']);
mysqli_query($conn, "SELECT * FROM users WHERE id = $esc"); // RES: sql.injection
mysqli_query($conn, "SELECT * FROM users WHERE id = '$esc'");
$ext = $_GET['ext'];
if ($ext == 'jpg' || $ext == 'png') { readfile("/srv/img/logo." . $ext); }
readfile("/srv/img/logo." . $ext); // RES: inj.path
switch ($mod) {
  case 1:
    $q3 = "SELECT * FROM t WHERE a = '" . $_GET['a'] . "'";
    mysqli_query($conn, $q3); // RES: sql.injection
    break;
}
$tipus = $_GET['tipus'];
$cel = "/srv/" . md5($tipus) . "." . $tipus;
if ($tipus == 'pdf') { unlink($cel); }
