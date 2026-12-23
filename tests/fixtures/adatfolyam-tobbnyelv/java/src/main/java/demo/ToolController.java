package demo;

@RestController
public class ToolController {
    @RequestMapping("/tool")
    public String tool(String name) throws Exception {
        Runtime.getRuntime().exec("tool " + name); // RES: inj.command
        return "ok";
    }
}
