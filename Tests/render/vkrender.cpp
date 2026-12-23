// Kleiner Vulkan-Ausführer für die Offline-Bühne: liest eine Befehlsliste (Puffer, Bilder, Pipelines, Zeichenaufrufe), die
// render.py aus der Szene und den übersetzten Unity-Shadern baut. Läuft auf der CPU (lavapipe), braucht keine Grafikkarte.
#include <vulkan/vulkan.h>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <fstream>
#include <iostream>
#include <map>
#include <sstream>
#include <string>
#include <vector>
#include <fcntl.h>
#include <sys/mman.h>
#include <sys/stat.h>
#define VK(x) do { VkResult r_ = (x); if (r_ != VK_SUCCESS) { fprintf(stderr, "Vulkan-Fehler %d: %s\n", r_, #x); exit(2); } } while (0)

static VkInstance inst; static VkPhysicalDevice phys; static VkDevice dev; static VkQueue queue; static VkCommandPool pool; static VkCommandBuffer cb; static VkPhysicalDeviceMemoryProperties memp;
static VkDescriptorPool dpool;

struct Buf { VkBuffer b; VkDeviceMemory m; size_t size; void* map; };
struct Img { VkImage i; VkDeviceMemory m; VkImageView view; VkFormat f; int w, h, layers, mips; bool depth, cube; std::map<int, VkImageView> tv; bool init = false; };
struct Pipe { VkPipeline p; VkPipelineLayout l; VkDescriptorSetLayout s[2]; };
static std::map<int, Buf> bufs; static std::map<int, Img> imgs; static std::map<int, VkSampler> smps; static std::map<int, VkShaderModule> shs; static std::map<int, Pipe> pipes;

static uint32_t memtype(uint32_t bits, VkMemoryPropertyFlags f) { for (uint32_t i = 0; i < memp.memoryTypeCount; i++) if ((bits >> i & 1) && (memp.memoryTypes[i].propertyFlags & f) == f) return i; fprintf(stderr, "kein Speicher\n"); exit(2); }

static Buf mkbuf(size_t n)
{
    Buf b; b.size = n;
    VkBufferCreateInfo ci{VK_STRUCTURE_TYPE_BUFFER_CREATE_INFO}; ci.size = n ? n : 16;
    ci.usage = VK_BUFFER_USAGE_VERTEX_BUFFER_BIT | VK_BUFFER_USAGE_INDEX_BUFFER_BIT | VK_BUFFER_USAGE_UNIFORM_BUFFER_BIT | VK_BUFFER_USAGE_STORAGE_BUFFER_BIT | VK_BUFFER_USAGE_TRANSFER_SRC_BIT | VK_BUFFER_USAGE_TRANSFER_DST_BIT;
    VK(vkCreateBuffer(dev, &ci, 0, &b.b));
    VkMemoryRequirements r; vkGetBufferMemoryRequirements(dev, b.b, &r);
    VkMemoryAllocateInfo ai{VK_STRUCTURE_TYPE_MEMORY_ALLOCATE_INFO}; ai.allocationSize = r.size; ai.memoryTypeIndex = memtype(r.memoryTypeBits, VK_MEMORY_PROPERTY_HOST_VISIBLE_BIT | VK_MEMORY_PROPERTY_HOST_COHERENT_BIT);
    VK(vkAllocateMemory(dev, &ai, 0, &b.m)); VK(vkBindBufferMemory(dev, b.b, b.m, 0)); VK(vkMapMemory(dev, b.m, 0, VK_WHOLE_SIZE, 0, &b.map));
    return b;
}

static void begincb() { VkCommandBufferBeginInfo bi{VK_STRUCTURE_TYPE_COMMAND_BUFFER_BEGIN_INFO}; VK(vkResetCommandBuffer(cb, 0)); VK(vkBeginCommandBuffer(cb, &bi)); }
static void submit() { VK(vkEndCommandBuffer(cb)); VkSubmitInfo si{VK_STRUCTURE_TYPE_SUBMIT_INFO}; si.commandBufferCount = 1; si.pCommandBuffers = &cb; VK(vkQueueSubmit(queue, 1, &si, 0)); VK(vkQueueWaitIdle(queue)); }

static VkFormat fmt(const std::string& s)
{
    if (s == "rgba8") return VK_FORMAT_R8G8B8A8_UNORM; if (s == "srgba8") return VK_FORMAT_R8G8B8A8_SRGB; if (s == "rgba16f") return VK_FORMAT_R16G16B16A16_SFLOAT; if (s == "rgba32f") return VK_FORMAT_R32G32B32A32_SFLOAT;
    if (s == "r32f") return VK_FORMAT_R32_SFLOAT; if (s == "d32") return VK_FORMAT_D32_SFLOAT; if (s == "-") return VK_FORMAT_UNDEFINED; fprintf(stderr, "Format %s?\n", s.c_str()); exit(2);
}
static int bpp(VkFormat f) { return f == VK_FORMAT_R16G16B16A16_SFLOAT ? 8 : f == VK_FORMAT_R32G32B32A32_SFLOAT ? 16 : 4; }

static VkImageView mkview(Img& g, VkImageViewType t, int mip, int nm, int layer, int nl)
{
    VkImageViewCreateInfo v{VK_STRUCTURE_TYPE_IMAGE_VIEW_CREATE_INFO}; v.image = g.i; v.viewType = t; v.format = g.f;
    v.subresourceRange = {(VkImageAspectFlags)(g.depth ? VK_IMAGE_ASPECT_DEPTH_BIT : VK_IMAGE_ASPECT_COLOR_BIT), (uint32_t)mip, (uint32_t)nm, (uint32_t)layer, (uint32_t)nl};
    VkImageView r; VK(vkCreateImageView(dev, &v, 0, &r)); return r;
}

static Img mkimg(int w, int h, int layers, int mips, VkFormat f, const std::string& flags)
{
    Img g; g.w = w; g.h = h; g.layers = layers; g.mips = mips; g.f = f; g.depth = f == VK_FORMAT_D32_SFLOAT; g.cube = flags.find('c') != std::string::npos; bool arr = flags.find('a') != std::string::npos;
    VkImageCreateInfo ci{VK_STRUCTURE_TYPE_IMAGE_CREATE_INFO}; ci.imageType = VK_IMAGE_TYPE_2D; ci.format = f; ci.extent = {(uint32_t)w, (uint32_t)h, 1}; ci.mipLevels = mips; ci.arrayLayers = layers; ci.samples = VK_SAMPLE_COUNT_1_BIT;
    ci.usage = VK_IMAGE_USAGE_SAMPLED_BIT | VK_IMAGE_USAGE_TRANSFER_DST_BIT | VK_IMAGE_USAGE_TRANSFER_SRC_BIT | (g.depth ? VK_IMAGE_USAGE_DEPTH_STENCIL_ATTACHMENT_BIT : f == VK_FORMAT_R8G8B8A8_SRGB ? 0 : VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT);
    if (g.cube) ci.flags = VK_IMAGE_CREATE_CUBE_COMPATIBLE_BIT;
    VK(vkCreateImage(dev, &ci, 0, &g.i));
    VkMemoryRequirements r; vkGetImageMemoryRequirements(dev, g.i, &r);
    VkMemoryAllocateInfo ai{VK_STRUCTURE_TYPE_MEMORY_ALLOCATE_INFO}; ai.allocationSize = r.size; ai.memoryTypeIndex = memtype(r.memoryTypeBits, 0);
    VK(vkAllocateMemory(dev, &ai, 0, &g.m)); VK(vkBindImageMemory(dev, g.i, g.m, 0));
    g.view = mkview(g, g.cube ? (layers > 6 || arr ? VK_IMAGE_VIEW_TYPE_CUBE_ARRAY : VK_IMAGE_VIEW_TYPE_CUBE) : arr ? VK_IMAGE_VIEW_TYPE_2D_ARRAY : VK_IMAGE_VIEW_TYPE_2D, 0, mips, 0, layers);
    begincb();
    VkImageMemoryBarrier b{VK_STRUCTURE_TYPE_IMAGE_MEMORY_BARRIER}; b.oldLayout = VK_IMAGE_LAYOUT_UNDEFINED; b.newLayout = VK_IMAGE_LAYOUT_GENERAL; b.image = g.i; b.srcQueueFamilyIndex = b.dstQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED; b.dstAccessMask = VK_ACCESS_MEMORY_WRITE_BIT;
    b.subresourceRange = {(VkImageAspectFlags)(g.depth ? VK_IMAGE_ASPECT_DEPTH_BIT : VK_IMAGE_ASPECT_COLOR_BIT), 0, (uint32_t)mips, 0, (uint32_t)layers};
    vkCmdPipelineBarrier(cb, VK_PIPELINE_STAGE_TOP_OF_PIPE_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, 0, 0, 0, 0, 0, 1, &b);
    submit();
    return g;
}

static VkBlendFactor bf(const std::string& s)
{
    static std::map<std::string, VkBlendFactor> m{{"One", VK_BLEND_FACTOR_ONE}, {"Zero", VK_BLEND_FACTOR_ZERO}, {"SrcAlpha", VK_BLEND_FACTOR_SRC_ALPHA}, {"OneMinusSrcAlpha", VK_BLEND_FACTOR_ONE_MINUS_SRC_ALPHA}, {"DstColor", VK_BLEND_FACTOR_DST_COLOR}, {"SrcColor", VK_BLEND_FACTOR_SRC_COLOR},
        {"OneMinusSrcColor", VK_BLEND_FACTOR_ONE_MINUS_SRC_COLOR}, {"OneMinusDstColor", VK_BLEND_FACTOR_ONE_MINUS_DST_COLOR}, {"DstAlpha", VK_BLEND_FACTOR_DST_ALPHA}, {"OneMinusDstAlpha", VK_BLEND_FACTOR_ONE_MINUS_DST_ALPHA}};
    auto i = m.find(s); if (i == m.end()) { fprintf(stderr, "Blend %s?\n", s.c_str()); exit(2); } return i->second;
}
static VkDescriptorType dt(char c) { return c == 'u' ? VK_DESCRIPTOR_TYPE_UNIFORM_BUFFER : c == 't' ? VK_DESCRIPTOR_TYPE_SAMPLED_IMAGE : c == 's' ? VK_DESCRIPTOR_TYPE_SAMPLER : VK_DESCRIPTOR_TYPE_STORAGE_BUFFER; }

int main(int argc, char** argv)
{
    // ---- Gerät
    VkApplicationInfo app{VK_STRUCTURE_TYPE_APPLICATION_INFO}; app.apiVersion = VK_API_VERSION_1_3;
    VkInstanceCreateInfo ici{VK_STRUCTURE_TYPE_INSTANCE_CREATE_INFO}; ici.pApplicationInfo = &app; VK(vkCreateInstance(&ici, 0, &inst));
    uint32_t n = 1; vkEnumeratePhysicalDevices(inst, &n, &phys); if (!n) { fprintf(stderr, "kein Vulkan-Gerät\n"); return 2; }
    vkGetPhysicalDeviceMemoryProperties(phys, &memp);
    float pr = 1; VkDeviceQueueCreateInfo qi{VK_STRUCTURE_TYPE_DEVICE_QUEUE_CREATE_INFO}; qi.queueCount = 1; qi.pQueuePriorities = &pr;
    VkPhysicalDeviceVulkan13Features f13{VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_VULKAN_1_3_FEATURES}; f13.dynamicRendering = 1; f13.shaderDemoteToHelperInvocation = 1;
    VkPhysicalDeviceVulkan12Features f12{VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_VULKAN_1_2_FEATURES}; f12.pNext = &f13; f12.scalarBlockLayout = 1; f12.uniformBufferStandardLayout = 1;
    VkPhysicalDeviceFeatures2 f2{VK_STRUCTURE_TYPE_PHYSICAL_DEVICE_FEATURES_2}; f2.pNext = &f12; f2.features.samplerAnisotropy = 1; f2.features.imageCubeArray = 1; f2.features.independentBlend = 1; f2.features.fillModeNonSolid = 1; f2.features.depthClamp = 1;
    VkDeviceCreateInfo dci{VK_STRUCTURE_TYPE_DEVICE_CREATE_INFO}; dci.pNext = &f2; dci.queueCreateInfoCount = 1; dci.pQueueCreateInfos = &qi; VK(vkCreateDevice(phys, &dci, 0, &dev));
    vkGetDeviceQueue(dev, 0, 0, &queue);
    VkCommandPoolCreateInfo pci{VK_STRUCTURE_TYPE_COMMAND_POOL_CREATE_INFO}; pci.flags = VK_COMMAND_POOL_CREATE_RESET_COMMAND_BUFFER_BIT; VK(vkCreateCommandPool(dev, &pci, 0, &pool));
    VkCommandBufferAllocateInfo cai{VK_STRUCTURE_TYPE_COMMAND_BUFFER_ALLOCATE_INFO}; cai.commandPool = pool; cai.level = VK_COMMAND_BUFFER_LEVEL_PRIMARY; cai.commandBufferCount = 1; VK(vkAllocateCommandBuffers(dev, &cai, &cb));
    VkDescriptorPoolSize ps[] = {{VK_DESCRIPTOR_TYPE_UNIFORM_BUFFER, 40000}, {VK_DESCRIPTOR_TYPE_SAMPLED_IMAGE, 40000}, {VK_DESCRIPTOR_TYPE_SAMPLER, 40000}, {VK_DESCRIPTOR_TYPE_STORAGE_BUFFER, 4000}};
    VkDescriptorPoolCreateInfo dpi{VK_STRUCTURE_TYPE_DESCRIPTOR_POOL_CREATE_INFO}; dpi.maxSets = 20000; dpi.poolSizeCount = 4; dpi.pPoolSizes = ps; VK(vkCreateDescriptorPool(dev, &dpi, 0, &dpool));

    std::vector<std::pair<char*, size_t>> blobs; std::ifstream in(argv[1]); std::string line; int ln = 0; int cw = 0, ch = 0;
    while (std::getline(in, line))
    {
        ln++; std::istringstream s(line); std::string c; if (!(s >> c) || c[0] == '#') continue;
        if (c == "blob") { std::string p; s >> p; int fd = open(p.c_str(), O_RDONLY); struct stat st; if (fd < 0 || fstat(fd, &st)) { fprintf(stderr, "%s?\n", p.c_str()); return 2; } blobs.push_back({(char*)mmap(0, st.st_size, PROT_READ, MAP_PRIVATE, fd, 0), (size_t)st.st_size}); }
        else if (c == "buffer") { int id, b; size_t o, z; s >> id >> b >> o >> z; Buf x = mkbuf(z); if (b >= 0) memcpy(x.map, blobs[b].first + o, z); else memset(x.map, 0, z); bufs[id] = x; }
        else if (c == "image") { int id, w, h, l, m; std::string f, fl; s >> id >> w >> h >> l >> m >> f >> fl; imgs[id] = mkimg(w, h, l, m, fmt(f), fl); }
        else if (c == "upload")
        {
            int id, mip, layer, b; size_t o; s >> id >> mip >> layer >> b >> o; Img& g = imgs[id]; int w = std::max(1, g.w >> mip), h = std::max(1, g.h >> mip); size_t z = (size_t)w * h * bpp(g.f);
            Buf t = mkbuf(z); memcpy(t.map, blobs[b].first + o, z); begincb();
            VkBufferImageCopy r{}; r.imageSubresource = {(VkImageAspectFlags)(g.depth ? VK_IMAGE_ASPECT_DEPTH_BIT : VK_IMAGE_ASPECT_COLOR_BIT), (uint32_t)mip, (uint32_t)layer, 1}; r.imageExtent = {(uint32_t)w, (uint32_t)h, 1};
            vkCmdCopyBufferToImage(cb, t.b, g.i, VK_IMAGE_LAYOUT_GENERAL, 1, &r); submit(); vkDestroyBuffer(dev, t.b, 0); vkFreeMemory(dev, t.m, 0);
        }
        else if (c == "genmips")
        {
            int id; s >> id; Img& g = imgs[id]; for (int m = 1; m < g.mips; m++) { begincb(); VkImageBlit b{}; b.srcSubresource = {VK_IMAGE_ASPECT_COLOR_BIT, (uint32_t)m - 1, 0, (uint32_t)g.layers}; b.dstSubresource = {VK_IMAGE_ASPECT_COLOR_BIT, (uint32_t)m, 0, (uint32_t)g.layers}; b.srcOffsets[1] = {std::max(1, g.w >> (m - 1)), std::max(1, g.h >> (m - 1)), 1}; b.dstOffsets[1] = {std::max(1, g.w >> m), std::max(1, g.h >> m), 1}; vkCmdBlitImage(cb, g.i, VK_IMAGE_LAYOUT_GENERAL, g.i, VK_IMAGE_LAYOUT_GENERAL, 1, &b, VK_FILTER_LINEAR); submit(); }
        }
        else if (c == "sampler")
        {
            int id, cmp; std::string f, a; s >> id >> f >> a >> cmp; VkSamplerCreateInfo i{VK_STRUCTURE_TYPE_SAMPLER_CREATE_INFO}; VkFilter fi = f == "pt" ? VK_FILTER_NEAREST : VK_FILTER_LINEAR; i.magFilter = i.minFilter = fi; i.mipmapMode = f == "tri" || f == "lin" ? VK_SAMPLER_MIPMAP_MODE_LINEAR : VK_SAMPLER_MIPMAP_MODE_NEAREST; i.maxLod = 16;
            i.addressModeU = i.addressModeV = i.addressModeW = a == "repeat" ? VK_SAMPLER_ADDRESS_MODE_REPEAT : VK_SAMPLER_ADDRESS_MODE_CLAMP_TO_EDGE; if (cmp) { i.compareEnable = 1; i.compareOp = VK_COMPARE_OP_GREATER_OR_EQUAL; } if (f == "tri") { i.anisotropyEnable = 1; i.maxAnisotropy = 8; } VkSampler x; VK(vkCreateSampler(dev, &i, 0, &x)); smps[id] = x;
        }
        else if (c == "shader") { int id; std::string p; s >> id >> p; std::ifstream f(p, std::ios::binary); std::string d((std::istreambuf_iterator<char>(f)), {}); VkShaderModuleCreateInfo i{VK_STRUCTURE_TYPE_SHADER_MODULE_CREATE_INFO}; i.codeSize = d.size(); i.pCode = (const uint32_t*)d.data(); VkShaderModule m; VK(vkCreateShaderModule(dev, &i, 0, &m)); shs[id] = m; }
        else if (c == "pipeline")
        {
            int id, vs, ps_, na; std::string ev, ep; s >> id >> vs >> ev >> ps_ >> ep >> na; std::vector<VkVertexInputAttributeDescription> at; std::vector<VkVertexInputBindingDescription> bd;
            for (int k = 0; k < na; k++) { int loc, nc, stride; s >> loc >> nc >> stride; VkFormat vf = nc == 1 ? VK_FORMAT_R32_SFLOAT : nc == 2 ? VK_FORMAT_R32G32_SFLOAT : nc == 3 ? VK_FORMAT_R32G32B32_SFLOAT : VK_FORMAT_R32G32B32A32_SFLOAT; at.push_back({(uint32_t)loc, (uint32_t)k, vf, 0}); bd.push_back({(uint32_t)k, (uint32_t)stride, VK_VERTEX_INPUT_RATE_VERTEX}); }
            std::string cf, df, cull, b0, b1, b2, b3, zt, cm; int zw; float bc, bs; s >> cf >> df >> cull >> b0; if (b0 != "0") s >> b1 >> b2 >> b3; s >> zt >> zw >> cm >> bc >> bs;
            Pipe p; for (int k = 0; k < 2; k++) { int nb; s >> nb; std::vector<VkDescriptorSetLayoutBinding> lb; for (int j = 0; j < nb; j++) { int b; char t; s >> b >> t; lb.push_back({(uint32_t)b, dt(t), 1, VK_SHADER_STAGE_ALL_GRAPHICS, 0}); } VkDescriptorSetLayoutCreateInfo li{VK_STRUCTURE_TYPE_DESCRIPTOR_SET_LAYOUT_CREATE_INFO}; li.bindingCount = lb.size(); li.pBindings = lb.data(); VK(vkCreateDescriptorSetLayout(dev, &li, 0, &p.s[k])); }
            VkPipelineLayoutCreateInfo pl{VK_STRUCTURE_TYPE_PIPELINE_LAYOUT_CREATE_INFO}; pl.setLayoutCount = 2; pl.pSetLayouts = p.s; VK(vkCreatePipelineLayout(dev, &pl, 0, &p.l));
            VkPipelineShaderStageCreateInfo st[2]{}; st[0] = {VK_STRUCTURE_TYPE_PIPELINE_SHADER_STAGE_CREATE_INFO, 0, 0, VK_SHADER_STAGE_VERTEX_BIT, shs[vs], ev.c_str(), 0}; if (ps_ >= 0) st[1] = {VK_STRUCTURE_TYPE_PIPELINE_SHADER_STAGE_CREATE_INFO, 0, 0, VK_SHADER_STAGE_FRAGMENT_BIT, shs[ps_], ep.c_str(), 0};
            VkPipelineVertexInputStateCreateInfo vi{VK_STRUCTURE_TYPE_PIPELINE_VERTEX_INPUT_STATE_CREATE_INFO}; vi.vertexBindingDescriptionCount = bd.size(); vi.pVertexBindingDescriptions = bd.data(); vi.vertexAttributeDescriptionCount = at.size(); vi.pVertexAttributeDescriptions = at.data();
            VkPipelineInputAssemblyStateCreateInfo ia{VK_STRUCTURE_TYPE_PIPELINE_INPUT_ASSEMBLY_STATE_CREATE_INFO}; ia.topology = VK_PRIMITIVE_TOPOLOGY_TRIANGLE_LIST; VkPipelineViewportStateCreateInfo vp{VK_STRUCTURE_TYPE_PIPELINE_VIEWPORT_STATE_CREATE_INFO}; vp.viewportCount = vp.scissorCount = 1;
            // Unity: Vorderseite im Uhrzeigersinn. Die Ansichtsfläche hat negative Höhe, dadurch gilt alles wie bei Direct3D (y nach oben).
            VkPipelineRasterizationStateCreateInfo rs{VK_STRUCTURE_TYPE_PIPELINE_RASTERIZATION_STATE_CREATE_INFO}; rs.polygonMode = VK_POLYGON_MODE_FILL; rs.lineWidth = 1; rs.frontFace = VK_FRONT_FACE_CLOCKWISE; rs.cullMode = cull == "Back" ? VK_CULL_MODE_BACK_BIT : cull == "Front" ? VK_CULL_MODE_FRONT_BIT : 0; rs.depthBiasEnable = bc != 0 || bs != 0; rs.depthBiasConstantFactor = bc; rs.depthBiasSlopeFactor = bs;
            VkPipelineMultisampleStateCreateInfo ms{VK_STRUCTURE_TYPE_PIPELINE_MULTISAMPLE_STATE_CREATE_INFO}; ms.rasterizationSamples = VK_SAMPLE_COUNT_1_BIT;
            VkPipelineDepthStencilStateCreateInfo ds{VK_STRUCTURE_TYPE_PIPELINE_DEPTH_STENCIL_STATE_CREATE_INFO}; ds.depthTestEnable = 1; ds.depthWriteEnable = zw; ds.depthCompareOp = zt == "Always" ? VK_COMPARE_OP_ALWAYS : zt == "Equal" ? VK_COMPARE_OP_EQUAL : VK_COMPARE_OP_GREATER_OR_EQUAL;   // umgekehrte Tiefe
            VkPipelineColorBlendAttachmentState ba{}; ba.colorWriteMask = cm == "0" ? 0 : 15; if (b0 != "0") { ba.blendEnable = 1; ba.srcColorBlendFactor = bf(b0); ba.dstColorBlendFactor = bf(b1); ba.srcAlphaBlendFactor = bf(b2); ba.dstAlphaBlendFactor = bf(b3); }
            VkPipelineColorBlendStateCreateInfo cbs{VK_STRUCTURE_TYPE_PIPELINE_COLOR_BLEND_STATE_CREATE_INFO}; cbs.attachmentCount = cf == "-" ? 0 : 1; cbs.pAttachments = &ba;
            VkDynamicState dyn[] = {VK_DYNAMIC_STATE_VIEWPORT, VK_DYNAMIC_STATE_SCISSOR}; VkPipelineDynamicStateCreateInfo dy{VK_STRUCTURE_TYPE_PIPELINE_DYNAMIC_STATE_CREATE_INFO}; dy.dynamicStateCount = 2; dy.pDynamicStates = dyn;
            VkFormat cff = fmt(cf); VkPipelineRenderingCreateInfo ri{VK_STRUCTURE_TYPE_PIPELINE_RENDERING_CREATE_INFO}; ri.colorAttachmentCount = cf == "-" ? 0 : 1; ri.pColorAttachmentFormats = &cff; ri.depthAttachmentFormat = fmt(df);
            VkGraphicsPipelineCreateInfo gi{VK_STRUCTURE_TYPE_GRAPHICS_PIPELINE_CREATE_INFO}; gi.pNext = &ri; gi.stageCount = ps_ >= 0 ? 2 : 1; gi.pStages = st; gi.pVertexInputState = &vi; gi.pInputAssemblyState = &ia; gi.pViewportState = &vp; gi.pRasterizationState = &rs; gi.pMultisampleState = &ms; gi.pDepthStencilState = &ds; gi.pColorBlendState = &cbs; gi.pDynamicState = &dy; gi.layout = p.l;
            VK(vkCreateGraphicsPipelines(dev, 0, 1, &gi, 0, &p.p)); pipes[id] = p;
        }
        else if (c == "begin")
        {
            std::string ci, di, cl, dl; int mip, layer, dlay; float cc[4]{}, cd = 0; s >> ci >> mip >> layer >> di >> dlay >> cw >> ch >> cl; if (cl == "clear") s >> cc[0] >> cc[1] >> cc[2] >> cc[3]; s >> dl; if (dl == "clear") s >> cd;
            begincb(); VkRenderingAttachmentInfo ca{VK_STRUCTURE_TYPE_RENDERING_ATTACHMENT_INFO}, da{VK_STRUCTURE_TYPE_RENDERING_ATTACHMENT_INFO}; VkRenderingInfo ri{VK_STRUCTURE_TYPE_RENDERING_INFO}; ri.renderArea = {{0, 0}, {(uint32_t)cw, (uint32_t)ch}}; ri.layerCount = 1;
            if (ci != "-") { Img& g = imgs[atoi(ci.c_str())]; int k = mip * 1000 + layer; if (!g.tv.count(k)) g.tv[k] = mkview(g, VK_IMAGE_VIEW_TYPE_2D, mip, 1, layer, 1); ca.imageView = g.tv[k]; ca.imageLayout = VK_IMAGE_LAYOUT_GENERAL; ca.loadOp = cl == "clear" ? VK_ATTACHMENT_LOAD_OP_CLEAR : VK_ATTACHMENT_LOAD_OP_LOAD; ca.storeOp = VK_ATTACHMENT_STORE_OP_STORE; memcpy(ca.clearValue.color.float32, cc, 16); ri.colorAttachmentCount = 1; ri.pColorAttachments = &ca; }
            if (di != "-") { Img& g = imgs[atoi(di.c_str())]; int k = dlay; if (!g.tv.count(k)) g.tv[k] = mkview(g, VK_IMAGE_VIEW_TYPE_2D, 0, 1, dlay, 1); da.imageView = g.tv[k]; da.imageLayout = VK_IMAGE_LAYOUT_GENERAL; da.loadOp = dl == "clear" ? VK_ATTACHMENT_LOAD_OP_CLEAR : VK_ATTACHMENT_LOAD_OP_LOAD; da.storeOp = VK_ATTACHMENT_STORE_OP_STORE; da.clearValue.depthStencil.depth = cd; ri.pDepthAttachment = &da; }
            vkCmdBeginRendering(cb, &ri); VkViewport v{0, (float)ch, (float)cw, -(float)ch, 0, 1}; VkRect2D sc{{0, 0}, {(uint32_t)cw, (uint32_t)ch}}; vkCmdSetViewport(cb, 0, 1, &v); vkCmdSetScissor(cb, 0, 1, &sc);
        }
        else if (c == "viewport") { float x, y, w, h; s >> x >> y >> w >> h; VkViewport v{x, y + h, w, -h, 0, 1}; VkRect2D sc{{(int)x, (int)y}, {(uint32_t)w, (uint32_t)h}}; vkCmdSetViewport(cb, 0, 1, &v); vkCmdSetScissor(cb, 0, 1, &sc); }
        else if (c == "draw")
        {
            int p, ib, cnt, nv, nd; size_t io; s >> p >> ib >> io >> cnt >> nv; Pipe& pp = pipes[p]; std::vector<VkBuffer> vb(nv); std::vector<VkDeviceSize> vo(nv); for (int k = 0; k < nv; k++) { int b; size_t o; s >> b >> o; vb[k] = bufs[b].b; vo[k] = o; } s >> nd;
            VkDescriptorSet ds[2]; VkDescriptorSetAllocateInfo da{VK_STRUCTURE_TYPE_DESCRIPTOR_SET_ALLOCATE_INFO}; da.descriptorPool = dpool; da.descriptorSetCount = 2; da.pSetLayouts = pp.s; VK(vkAllocateDescriptorSets(dev, &da, ds));
            std::vector<VkWriteDescriptorSet> w(nd); std::vector<VkDescriptorBufferInfo> bi(nd); std::vector<VkDescriptorImageInfo> ii(nd);
            for (int k = 0; k < nd; k++) { int st, b, id; char t; s >> st >> b >> t >> id; w[k] = {VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET}; w[k].dstSet = ds[st]; w[k].dstBinding = b; w[k].descriptorCount = 1; w[k].descriptorType = dt(t); if (t == 'u' || t == 'b') { size_t o, z; s >> o >> z; bi[k] = {bufs[id].b, o, z}; w[k].pBufferInfo = &bi[k]; } else if (t == 't') { ii[k] = {0, imgs[id].view, VK_IMAGE_LAYOUT_GENERAL}; w[k].pImageInfo = &ii[k]; } else { ii[k] = {smps[id], 0, VK_IMAGE_LAYOUT_UNDEFINED}; w[k].pImageInfo = &ii[k]; } }
            vkUpdateDescriptorSets(dev, nd, w.data(), 0, 0); vkCmdBindPipeline(cb, VK_PIPELINE_BIND_POINT_GRAPHICS, pp.p); vkCmdBindDescriptorSets(cb, VK_PIPELINE_BIND_POINT_GRAPHICS, pp.l, 0, 2, ds, 0, 0); if (nv) vkCmdBindVertexBuffers(cb, 0, nv, vb.data(), vo.data());
            if (ib >= 0) { vkCmdBindIndexBuffer(cb, bufs[ib].b, io, VK_INDEX_TYPE_UINT32); vkCmdDrawIndexed(cb, cnt, 1, 0, 0, 0); } else vkCmdDraw(cb, cnt, 1, 0, 0);
        }
        else if (c == "end") { vkCmdEndRendering(cb); VkMemoryBarrier mb{VK_STRUCTURE_TYPE_MEMORY_BARRIER}; mb.srcAccessMask = VK_ACCESS_MEMORY_WRITE_BIT; mb.dstAccessMask = VK_ACCESS_MEMORY_READ_BIT | VK_ACCESS_MEMORY_WRITE_BIT; vkCmdPipelineBarrier(cb, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, 0, 1, &mb, 0, 0, 0, 0); submit(); }
        else if (c == "copy") { int a, b; s >> a >> b; begincb(); VkImageCopy r{}; r.srcSubresource = {(VkImageAspectFlags)(imgs[a].depth ? VK_IMAGE_ASPECT_DEPTH_BIT : VK_IMAGE_ASPECT_COLOR_BIT), 0, 0, 1}; r.dstSubresource = r.srcSubresource; r.extent = {(uint32_t)imgs[a].w, (uint32_t)imgs[a].h, 1}; vkCmdCopyImage(cb, imgs[a].i, VK_IMAGE_LAYOUT_GENERAL, imgs[b].i, VK_IMAGE_LAYOUT_GENERAL, 1, &r); submit(); }
        else if (c == "readback")
        {
            int id, mip, layer; std::string p; s >> id >> mip >> layer >> p; Img& g = imgs[id]; int w = std::max(1, g.w >> mip), h = std::max(1, g.h >> mip); size_t z = (size_t)w * h * bpp(g.f); Buf t = mkbuf(z); begincb(); VkBufferImageCopy r{}; r.imageSubresource = {(VkImageAspectFlags)(g.depth ? VK_IMAGE_ASPECT_DEPTH_BIT : VK_IMAGE_ASPECT_COLOR_BIT), (uint32_t)mip, (uint32_t)layer, 1}; r.imageExtent = {(uint32_t)w, (uint32_t)h, 1}; vkCmdCopyImageToBuffer(cb, g.i, VK_IMAGE_LAYOUT_GENERAL, t.b, 1, &r); submit(); FILE* f = fopen(p.c_str(), "wb"); fwrite(t.map, 1, z, f); fclose(f); vkDestroyBuffer(dev, t.b, 0); vkFreeMemory(dev, t.m, 0);
        }
        else { fprintf(stderr, "Zeile %d: %s?\n", ln, c.c_str()); return 2; }
    }
    vkDeviceWaitIdle(dev);
    return 0;
}
